namespace WindowsPtt.Services;

public sealed class ApplicationLifetime : IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private readonly object _sync = new();
    private readonly HashSet<Task> _tasks = [];
    private bool _disposed;

    public CancellationToken Token => _cancellation.Token;

    public void Cancel()
    {
        _cancellation.Cancel();
    }

    public Task Track(Task task)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _tasks.Add(task);
        }

        _ = ObserveAsync(task);
        return task;
    }

    public async Task CancelAndWaitAsync()
    {
        Cancel();

        while (true)
        {
            Task[] tasks;
            lock (_sync)
            {
                // Drop finished work here rather than waiting for ObserveAsync, whose cleanup may be
                // queued behind this loop on the UI thread.
                _tasks.RemoveWhere(task => task.IsCompleted);
                tasks = _tasks.ToArray();
            }

            if (tasks.Length == 0)
            {
                return;
            }

            try
            {
                await Task.WhenAll(tasks);
            }
            catch
            {
                // The owner observes and logs operation failures.
            }
        }
    }

    private async Task ObserveAsync(Task task)
    {
        try
        {
            await task;
        }
        catch
        {
            // The operation itself owns error reporting.
        }
        finally
        {
            lock (_sync)
            {
                _tasks.Remove(task);
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        _cancellation.Cancel();
        _cancellation.Dispose();
    }
}
