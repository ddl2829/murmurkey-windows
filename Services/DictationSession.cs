using System.Diagnostics;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

/// <summary>
/// One dictation: the microphone recording, the screenshots taken during it (each splits the
/// audio at the moment it was taken), an optional live preview, and the final transcript.
/// </summary>
public sealed class DictationSession : IDisposable
{
    private static readonly TimeSpan MinimumSegment = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan PreviewInterval = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan PreviewMinimumAudio = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PreviewWindow = TimeSpan.FromSeconds(30);

    private readonly AppSettings _settings;
    private readonly WhisperTranscriber _transcriber;
    private readonly TranscriptDictionary _dictionary;
    private readonly AppLogger _logger;
    private readonly CancellationTokenSource _previewCancellation;
    private readonly object _sync = new();
    private readonly List<(long Offset, string Path)> _screenshots = new();
    private Task _previewLoop = Task.CompletedTask;
    private string _earlierPreview = string.Empty;
    private string _currentPreview = string.Empty;

    public DictationSession(RecordingSession recording, bool handsFree, AppSettings settings, WhisperTranscriber transcriber, TranscriptDictionary dictionary, AppLogger logger, CancellationToken lifetime)
    {
        Recording = recording;
        HandsFree = handsFree;
        _settings = settings;
        _transcriber = transcriber;
        _dictionary = dictionary;
        _logger = logger;
        _previewCancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
    }

    public RecordingSession Recording { get; }

    public bool HandsFree { get; }

    public long StartedTimestamp { get; } = Stopwatch.GetTimestamp();

    /// <summary>Set when the recording turned out to be a quick tap and should not be transcribed.</summary>
    public bool Discard { get; set; }

    /// <summary>Raised from a background thread with the text recognized so far.</summary>
    public event Action<string>? PreviewChanged;

    public int ScreenshotCount
    {
        get
        {
            lock (_sync)
            {
                return _screenshots.Count;
            }
        }
    }

    public void StartPreview()
    {
        if (_settings.LivePreview)
        {
            _previewLoop = Task.Run(() => RunPreviewAsync(_previewCancellation.Token));
        }
    }

    /// <summary>Marks a screenshot at the current point of the recording.</summary>
    public void AddScreenshot(string path)
    {
        lock (_sync)
        {
            _screenshots.Add((Recording.Length, path));
            _earlierPreview = JoinPreview(_earlierPreview, _currentPreview, $"[screenshot {_screenshots.Count}]");
            _currentPreview = string.Empty;
        }

        PreviewChanged?.Invoke(GetPreview());
    }

    /// <summary>Drops a screenshot marker whose capture failed; its audio joins the next segment.</summary>
    public void RemoveScreenshot(string path)
    {
        lock (_sync)
        {
            _screenshots.RemoveAll(screenshot => screenshot.Path == path);
        }
    }

    public async Task StopPreviewAsync()
    {
        _previewCancellation.Cancel();
        try
        {
            await _previewLoop;
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>Transcribes each segment between screenshots and returns the text to paste.</summary>
    public async Task<string> TranscribeAsync(CancellationToken cancellationToken)
    {
        await StopPreviewAsync();

        List<(long Offset, string Path)> screenshots;
        lock (_sync)
        {
            screenshots = _screenshots.ToList();
        }

        var boundaries = screenshots.Select(screenshot => screenshot.Offset).Append(Recording.Length).ToList();
        var segments = new List<string>(boundaries.Count);
        long start = 0;
        foreach (var end in boundaries)
        {
            segments.Add(Recording.ToDuration(end - start) < MinimumSegment
                ? string.Empty
                : await TranscribeRangeAsync(start, end, verbose: true, cancellationToken));
            start = end;
        }

        return TranscriptComposer.Compose(segments, screenshots.Select(screenshot => screenshot.Path).ToList(), _dictionary);
    }

    private async Task RunPreviewAsync(CancellationToken cancellationToken)
    {
        long lastEnd = -1;
        try
        {
            while (true)
            {
                await Task.Delay(PreviewInterval, cancellationToken);
                long segmentStart;
                int screenshotCount;
                lock (_sync)
                {
                    screenshotCount = _screenshots.Count;
                    segmentStart = screenshotCount > 0 ? _screenshots[^1].Offset : 0;
                }

                var end = Recording.Length;
                if (end == lastEnd || Recording.ToDuration(end - segmentStart) < PreviewMinimumAudio)
                {
                    continue;
                }

                var start = Math.Max(segmentStart, end - Recording.ToBytes(PreviewWindow));
                var raw = await TranscribeRangeAsync(start, end, verbose: false, cancellationToken);
                lastEnd = end;
                var text = TranscriptFilter.TryGetPasteableText(raw, out var filtered) ? _dictionary.Apply(filtered) : string.Empty;
                lock (_sync)
                {
                    // A screenshot taken during this pass started a new segment; this text belongs to the old one.
                    if (_screenshots.Count != screenshotCount)
                    {
                        continue;
                    }

                    _currentPreview = text;
                }

                PreviewChanged?.Invoke(GetPreview());
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.Error("Live preview stopped after an error; the final transcript is unaffected.", ex);
        }
    }

    private async Task<string> TranscribeRangeAsync(long start, long end, bool verbose, CancellationToken cancellationToken)
    {
        var path = Path.Combine(Path.GetTempPath(), $"windows-ptt-{Guid.NewGuid():N}.wav");
        try
        {
            Recording.WriteWav(path, start, end);
            return await _transcriber.TranscribeAsync(_settings, path, cancellationToken, verbose);
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Error($"Failed to delete temporary audio '{path}'.", ex);
            }
        }
    }

    private string GetPreview()
    {
        lock (_sync)
        {
            return JoinPreview(_earlierPreview, _currentPreview);
        }
    }

    private static string JoinPreview(params string[] parts) => string.Join(' ', parts.Where(part => part.Length > 0));

    public void Dispose()
    {
        _previewCancellation.Cancel();
        _previewCancellation.Dispose();
        Recording.Dispose();
    }
}
