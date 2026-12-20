using NAudio.Wave;

namespace WindowsPtt.Services;

/// <summary>
/// Listens on the microphone between dictations for the wake phrase. A simple level detector
/// cuts the audio into utterances (speech followed by a pause); each one is transcribed and
/// checked for the start phrase. Nothing is kept: audio lives in memory until its utterance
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
    // Long speech is cut into 5 s pieces; each piece repeats the end of the last, so a phrase
    // spoken across a cut is still heard whole.
    private static readonly TimeSpan CutOverlap = TimeSpan.FromMilliseconds(1500);
    private const double MinimumThreshold = 0.008;

    private readonly WaveIn _waveIn;
    private readonly Func<string, CancellationToken, Task<string>> _transcribe;
    private readonly WakePhrase _phrase;
    private readonly AppLogger _logger;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Queue<byte[]> _preRoll = new();
    private readonly MemoryStream _utterance = new();
    private readonly object _sync = new();
    private double _noiseFloor = 0.005;
    private bool _inSpeech;
    private TimeSpan _speech;
    private TimeSpan _silence;
    private bool _checking;
    private (byte[] Audio, TimeSpan Speech)? _waiting;
    private bool _disposed;

    public WakeWordListener(int deviceNumber, WakePhrase phrase, Func<string, CancellationToken, Task<string>> transcribe, AppLogger logger)
    {
        _phrase = phrase;
        _transcribe = transcribe;
        _logger = logger;
        _waveIn = new WaveIn
        {
            DeviceNumber = deviceNumber,
            WaveFormat = new WaveFormat(SampleRate, 16, 1),
            BufferMilliseconds = BufferMilliseconds
        };
        _waveIn.DataAvailable += OnDataAvailable;
        _waveIn.RecordingStopped += OnRecordingStopped;
    }

    /// <summary>Raised on a background thread with whatever was said after the wake phrase.</summary>
    public event Action<string>? Detected;

    /// <summary>Raised when capture stops on its own, for example when the microphone is unplugged.</summary>
    public event Action<Exception?>? Failed;

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        lock (_sync)
        {
            if (_disposed) return;
        }

        Failed?.Invoke(e.Exception);
    }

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
        var threshold = Math.Max(MinimumThreshold, _noiseFloor * 3.5);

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
        if (_silence >= EndSilence)
        {
            _inSpeech = false;
            if (_speech >= MinimumSpeech) Queue(_utterance.ToArray(), _speech);
        }
        else if (length >= MaximumUtterance)
        {
            var audio = _utterance.ToArray();
            if (_speech >= MinimumSpeech) Queue(audio, _speech);
            // Still talking: carry the end of this piece into the next one.
            var overlap = (int)(CutOverlap.TotalSeconds * SampleRate) * 2;
            _utterance.SetLength(0);
            _utterance.Write(audio, audio.Length - overlap, overlap);
            _speech = CutOverlap;
        }
    }

    /// <summary>
    /// Checks utterances one at a time. While one is being checked, the newest arrival waits its
    /// turn; an older waiting one is dropped, since the newest is likeliest to hold the phrase.
    /// </summary>
    private void Queue(byte[] audio, TimeSpan speech)
    {
        if (_checking)
        {
            _waiting = (audio, speech);
            return;
        }

        _checking = true;
        _ = CheckAsync(audio, speech);
    }

    private async Task CheckAsync(byte[] audio, TimeSpan speech)
    {
        await Task.Yield();
        while (true)
        {
            await CheckOneAsync(audio, speech);
            lock (_sync)
            {
                if (_waiting is not { } next || _disposed)
                {
                    _waiting = null;
                    _checking = false;
                    return;
                }

                (audio, speech) = next;
                _waiting = null;
            }
        }
    }

    private async Task CheckOneAsync(byte[] audio, TimeSpan speech)
    {
        var path = Path.Combine(Path.GetTempPath(), $"windows-ptt-wake-{Guid.NewGuid():N}.wav");
        try
        {
            await using (var writer = new WaveFileWriter(path, new WaveFormat(SampleRate, 16, 1)))
            {
                writer.Write(audio, 0, audio.Length);
            }

            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            var text = await _transcribe(path, _stopping.Token);
            var heard = _phrase.TryFind(text, out var after);
            // No text is logged: this is whatever was said near the microphone.
            _logger.Info($"Wake phrase check. speech_ms={speech.TotalMilliseconds:N0}, words={text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length}, heard={heard}, elapsed_ms={System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:N0}");
            if (heard && !_stopping.IsCancellationRequested)
            {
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
        }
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
        _waveIn.RecordingStopped -= OnRecordingStopped;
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
