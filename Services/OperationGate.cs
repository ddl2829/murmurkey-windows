namespace WindowsPtt.Services;

public sealed class OperationGate : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private int _busy;

    public bool IsBusy => Volatile.Read(ref _busy) == 1;

    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        Volatile.Write(ref _busy, 1);
        return new Lease(this);
    }

    public void Dispose()
    {
        _semaphore.Dispose();
    }

    private void Release()
    {
        Volatile.Write(ref _busy, 0);
        _semaphore.Release();
    }

    private sealed class Lease(OperationGate owner) : IDisposable
    {
        private OperationGate? _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.Release();
        }
    }
}
