using NAudio.Wave;

namespace WindowsPtt.Services;

/// <summary>
/// Captures microphone audio into memory. Ranges of it can be written out as WAV files, so a
/// recording can be previewed while it runs and split at screenshot points when it ends.
/// </summary>
public sealed class RecordingSession : IDisposable
{
    private readonly WaveInEvent _waveIn;
    private readonly MemoryStream _audio = new();
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object _audioSync = new();
    private bool _disposed;

    public RecordingSession(int deviceNumber, int sampleRate, int channels)
    {
        _waveIn = new WaveInEvent
        {
            DeviceNumber = deviceNumber,
            WaveFormat = new WaveFormat(sampleRate, channels)
        };
        _waveIn.DataAvailable += OnDataAvailable;
        _waveIn.RecordingStopped += OnRecordingStopped;
    }

    public WaveFormat Format => _waveIn.WaveFormat;

    /// <summary>Bytes of audio captured so far; always a whole number of sample frames.</summary>
    public long Length
    {
        get
        {
            lock (_audioSync)
            {
                return _audio.Length;
            }
        }
    }

    public Task Completion => _completion.Task;

    public event EventHandler<StoppedEventArgs>? Stopped;

    public TimeSpan ToDuration(long bytes) => TimeSpan.FromSeconds((double)bytes / Format.AverageBytesPerSecond);

    public long ToBytes(TimeSpan duration)
    {
        var bytes = (long)(duration.TotalSeconds * Format.AverageBytesPerSecond);
        return bytes - bytes % Format.BlockAlign;
    }

    public void Start()
    {
        _waveIn.StartRecording();
    }

    public void Stop()
    {
        _waveIn.StopRecording();
    }

    /// <summary>Writes captured audio in [start, end) to a WAV file.</summary>
    public void WriteWav(string path, long start, long end)
    {
        byte[] buffer;
        lock (_audioSync)
        {
            end = Math.Min(end, _audio.Length);
            start = Math.Clamp(start, 0, end);
            buffer = new byte[end - start];
            Array.Copy(_audio.GetBuffer(), start, buffer, 0, buffer.Length);
        }

        using var writer = new WaveFileWriter(path, Format);
        writer.Write(buffer, 0, buffer.Length);
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        lock (_audioSync)
        {
            if (!_disposed)
            {
                _audio.Write(e.Buffer, 0, e.BytesRecorded);
            }
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        try
        {
            _waveIn.DataAvailable -= OnDataAvailable;
            _waveIn.RecordingStopped -= OnRecordingStopped;
            Stopped?.Invoke(this, e);
        }
        finally
        {
            _completion.TrySetResult();
        }
    }

    public void Dispose()
    {
        lock (_audioSync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        _waveIn.DataAvailable -= OnDataAvailable;
        _waveIn.RecordingStopped -= OnRecordingStopped;
        _waveIn.Dispose();
        lock (_audioSync)
        {
            _audio.Dispose();
        }

        _completion.TrySetResult();
    }
}
