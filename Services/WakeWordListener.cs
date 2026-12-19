using NAudio.Wave;

namespace WindowsPtt.Services;

/// <summary>
/// Listens on the microphone between dictations for the wake phrase. A simple level detector
/// cuts the audio into utterances (speech followed by a pause); each one is transcribed and
/// checked for "start transcription". Nothing is kept: audio lives in memory until its utterance
/// is checked, and the temporary WAV is deleted right after.
/// </summary>
public sealed class WakeWordListener : IDisposable
{
    private const int SampleRate = 16000;
    private const int BufferMilliseconds = 50;
    private static readonly TimeSpan PreRoll = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan EndSilence = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan MinimumSpeech = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan MaximumUtterance = TimeSpan.FromSeconds(5);

    private readonly WaveInEvent _waveIn;
    private readonly Func<string, CancellationToken, Task<string>> _transcribe;
    private readonly AppLogger _logger;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Queue<byte[]> _preRoll = new();
    private readonly MemoryStream _utterance = new();
    private readonly object _sync = new();
    private double _noiseFloor = 0.005;
    private bool _inSpeech;
    private TimeSpan _speech;
    private TimeSpan _silence;
    private int _checking;
    private bool _disposed;

    public WakeWordListener(int deviceNumber, Func<string, CancellationToken, Task<string>> transcribe, AppLogger logger)
    {
        _transcribe = transcribe;
        _logger = logger;
        _waveIn = new WaveInEvent
        {
            DeviceNumber = deviceNumber,
            WaveFormat = new WaveFormat(SampleRate, 16, 1),
            BufferMilliseconds = BufferMilliseconds
        };
        _waveIn.DataAvailable += OnDataAvailable;
    }

    /// <summary>Raised on a background thread with whatever was said after the wake phrase.</summary>
    public event Action<string>? Detected;

    public void Start() => _waveIn.StartRecording();

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        // The capture thread can deliver a last buffer while Dispose runs on the UI thread.
        lock (_sync)
        {
            if (!_disposed && e.BytesRecorded > 0) Process(e);
        }
    }

    private void Process(WaveInEventArgs e)
    {
        var buffer = e.Buffer.AsSpan(0, e.BytesRecorded).ToArray();
        var duration = TimeSpan.FromSeconds((double)buffer.Length / (SampleRate * 2));
        var level = Level(buffer);
        var threshold = Math.Max(0.012, _noiseFloor * 3.5);

        if (!_inSpeech)
        {
            if (level > threshold)
            {
                _inSpeech = true;
                _speech = TimeSpan.Zero;
                _silence = TimeSpan.Zero;
                _utterance.SetLength(0);
                foreach (var earlier in _preRoll) _utterance.Write(earlier);
                _preRoll.Clear();
            }
            else
            {
                // Track background noise so a fan or hum does not count as speech.
                _noiseFloor = _noiseFloor * 0.95 + level * 0.05;
                _preRoll.Enqueue(buffer);
                while (_preRoll.Count * BufferMilliseconds > PreRoll.TotalMilliseconds) _preRoll.Dequeue();
                return;
            }
        }

        _utterance.Write(buffer);
        if (level > threshold * 0.7)
        {
            _speech += duration;
            _silence = TimeSpan.Zero;
        }
        else
        {
            _silence += duration;
        }

        var length = TimeSpan.FromSeconds((double)_utterance.Length / (SampleRate * 2));
        if (_silence >= EndSilence || length >= MaximumUtterance)
        {
            _inSpeech = false;
            if (_speech >= MinimumSpeech) Check(_utterance.ToArray());
        }
    }

    /// <summary>Transcribes one utterance unless an earlier one is still being checked; then it is skipped.</summary>
    private void Check(byte[] audio)
    {
        if (Interlocked.CompareExchange(ref _checking, 1, 0) != 0) return;
        _ = Task.Run(async () =>
        {
            var path = Path.Combine(Path.GetTempPath(), $"windows-ptt-wake-{Guid.NewGuid():N}.wav");
            try
            {
                await using (var writer = new WaveFileWriter(path, new WaveFormat(SampleRate, 16, 1)))
                {
                    writer.Write(audio, 0, audio.Length);
                }

                var text = await _transcribe(path, _stopping.Token);
                if (!_stopping.IsCancellationRequested && WakePhrase.TryFindStart(text, out var after))
                {
                    _logger.Info("Wake phrase heard.");
                    Detected?.Invoke(after);
                }
            }
            catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logger.Error("Wake phrase check failed.", ex);
            }
            finally
            {
                try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                Interlocked.Exchange(ref _checking, 0);
            }
        });
    }

    private static double Level(byte[] buffer)
    {
        double sum = 0;
        var samples = buffer.Length / 2;
        for (var i = 0; i < samples; i++)
        {
            double sample = BitConverter.ToInt16(buffer, i * 2);
            sum += sample * sample;
        }

        return samples == 0 ? 0 : Math.Sqrt(sum / samples) / short.MaxValue;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
        }

        _stopping.Cancel();
        _waveIn.DataAvailable -= OnDataAvailable;
        try
        {
            _waveIn.StopRecording();
        }
        catch (Exception ex)
        {
            _logger.Error("Could not stop the wake phrase microphone.", ex);
        }

        _waveIn.Dispose();
        _utterance.Dispose();
        // The token source is left for the GC: a check still running may observe it.
    }
}
