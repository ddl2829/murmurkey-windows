using NAudio.Wave;

namespace WindowsPtt.Services;

public sealed class RecordingSession : IDisposable
{
    private readonly WaveInEvent _waveIn;
    private readonly WaveFileWriter _writer;
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object _writerSync = new();
    private bool _disposed;

    public RecordingSession(string outputPath, int sampleRate, int channels)
    {
        OutputPath = outputPath;
        _waveIn = new WaveInEvent
        {
            WaveFormat = new WaveFormat(sampleRate, channels)
        };
        try
        {
            _writer = new WaveFileWriter(outputPath, _waveIn.WaveFormat);
        }
        catch
        {
            _waveIn.Dispose();
            throw;
        }

        _waveIn.DataAvailable += OnDataAvailable;
        _waveIn.RecordingStopped += OnRecordingStopped;
    }

    public string OutputPath { get; }

    public Task Completion => _completion.Task;

    public event EventHandler<StoppedEventArgs>? Stopped;

    public void Start()
    {
        _waveIn.StartRecording();
    }

    public void Stop()
    {
        _waveIn.StopRecording();
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        lock (_writerSync)
        {
            if (_disposed)
            {
                return;
            }

            _writer.Write(e.Buffer, 0, e.BytesRecorded);
            _writer.Flush();
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        try
        {
            DisposeCore(complete: false);
            Stopped?.Invoke(this, e);
        }
        finally
        {
            _completion.TrySetResult();
        }
    }

    public void Dispose()
    {
        DisposeCore(complete: true);
    }

    private void DisposeCore(bool complete)
    {
        if (_disposed)
        {
            if (complete)
            {
                _completion.TrySetResult();
            }

            return;
        }

        _waveIn.DataAvailable -= OnDataAvailable;
        _waveIn.RecordingStopped -= OnRecordingStopped;
        lock (_writerSync)
        {
            _disposed = true;
            _writer.Dispose();
        }

        _waveIn.Dispose();
        if (complete)
        {
            _completion.TrySetResult();
        }
    }
}
