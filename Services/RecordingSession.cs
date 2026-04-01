using NAudio.Wave;

namespace WindowsPtt.Services;

public sealed class RecordingSession : IDisposable
{
    private readonly WaveInEvent _waveIn;
    private readonly WaveFileWriter _writer;
    private bool _disposed;

    public RecordingSession(string outputPath, int sampleRate, int channels)
    {
        OutputPath = outputPath;
        _waveIn = new WaveInEvent
        {
            WaveFormat = new WaveFormat(sampleRate, channels)
        };
        _writer = new WaveFileWriter(outputPath, _waveIn.WaveFormat);
        _waveIn.DataAvailable += OnDataAvailable;
        _waveIn.RecordingStopped += OnRecordingStopped;
    }

    public string OutputPath { get; }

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
        _writer.Write(e.Buffer, 0, e.BytesRecorded);
        _writer.Flush();
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        Dispose();
        Stopped?.Invoke(this, e);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _waveIn.DataAvailable -= OnDataAvailable;
        _waveIn.RecordingStopped -= OnRecordingStopped;
        _waveIn.Dispose();
        _writer.Dispose();
    }
}
