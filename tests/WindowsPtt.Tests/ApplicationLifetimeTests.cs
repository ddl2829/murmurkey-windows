using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class ApplicationLifetimeTests
{
    [Theory]
    [InlineData("runtime download")]
    [InlineData("model download")]
    [InlineData("recording delay")]
    [InlineData("transcription")]
    [InlineData("clipboard paste")]
    public async Task ShutdownCancelsAndWaitsForEveryTrackedStage(string stage)
    {
        using var lifetime = new ApplicationLifetime();
        var disposed = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var task = RunStageAsync();
        _ = lifetime.Track(task);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await lifetime.CancelAndWaitAsync().WaitAsync(TimeSpan.FromSeconds(5));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(disposed == 1, $"{stage} resources were disposed {disposed} times.");

        async Task RunStageAsync()
        {
            using var resource = new CallbackDisposable(() => Interlocked.Increment(ref disposed));
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, lifetime.Token);
        }
    }

    [Fact]
    public async Task FailedOperationDoesNotPreventLaterSuccessfulOperation()
    {
        using var lifetime = new ApplicationLifetime();

        _ = lifetime.Track(Task.FromException(new InvalidOperationException("first dictation failed")));
        await Task.Yield();

        var recovered = false;
        var next = Task.Run(() => recovered = true);
        _ = lifetime.Track(next);
        await next;

        Assert.True(recovered);
        await lifetime.CancelAndWaitAsync();
    }

    [Fact]
    public void DisposeIsIdempotent()
    {
        var lifetime = new ApplicationLifetime();

        lifetime.Dispose();
        lifetime.Dispose();
    }

    private sealed class CallbackDisposable(Action dispose) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                dispose();
            }
        }
    }
}
