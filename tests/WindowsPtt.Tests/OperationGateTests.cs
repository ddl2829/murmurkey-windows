using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class OperationGateTests
{
    [Fact]
    public async Task LeaseReleasesExactlyOnceAndLaterDictationRecoversAfterFailure()
    {
        using var gate = new OperationGate();
        IDisposable? failedLease = null;

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            using var lease = await gate.EnterAsync(CancellationToken.None);
            failedLease = lease;
            throw new InvalidOperationException("transcription failed");
        });

        failedLease!.Dispose();
        Assert.False(gate.IsBusy);

        using var recoveredLease = await gate.EnterAsync(CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(gate.IsBusy);
    }
}
