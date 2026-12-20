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
    private static readonly TimeSpan PreviewPollInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan PreviewMinimumPeriod = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan PreviewMinimumAudio = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan PreviewCommitAfter = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan PreviewForceCommit = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan PreviewPauseLength = TimeSpan.FromMilliseconds(250);
    private const double PreviewPauseRatio = 0.25;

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
    private readonly string _wakePrefix = string.Empty;
    private int _stopPhraseRaised;
    private readonly WakePhrase? _stopPhrase;

    /// <param name="wakePrefix">
    /// For a dictation started by the wake phrase, whatever was said after the phrase in the same
    /// breath (null otherwise). It starts the transcript, and <paramref name="stopPhrase"/> ends it.
    /// </param>
    public DictationSession(RecordingSession recording, bool handsFree, AppSettings settings, WhisperTranscriber transcriber, TranscriptDictionary dictionary, AppLogger logger, CancellationToken lifetime, string? wakePrefix = null, WakePhrase? stopPhrase = null)
    {
        Recording = recording;
        HandsFree = handsFree;
        _settings = settings;
        _transcriber = transcriber;
        _dictionary = dictionary;
        _logger = logger;
        _previewCancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        if (wakePrefix is not null)
        {
            StartedByWakePhrase = true;
            _stopPhrase = stopPhrase ?? new WakePhrase(WakePhrase.DefaultStop);
            // Words said right after the phrase start the text, so they start a sentence. The final
            // pass composes the raw words (dictionary once, so its casing wins); the preview shows
            // them polished.
            _wakePrefix = Capitalize(wakePrefix.Trim());
            _earlierPreview = Capitalize(Polish(wakePrefix));
        }
    }

    /// <summary>True when the wake phrase started this dictation; saying the stop phrase then ends it.</summary>
    public bool StartedByWakePhrase { get; }

    /// <summary>Raised once, from a background thread, when the stop phrase is heard.</summary>
    public event Action? StopPhraseHeard;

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
        // A wake-phrase dictation needs the running transcription to hear the stop phrase.
        if (_settings.LivePreview || StartedByWakePhrase)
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

        // Words said right after the wake phrase join the first segment, so "scratch that" can reach
        // them. On their own line, so a prefix that is only "(music)" is still filtered as a marker.
        // Anything said after a stop phrase in the same breath is not part of the dictation.
        var prefix = _stopPhrase?.TrimFrom(_wakePrefix) ?? _wakePrefix;
        segments[0] = string.Join('\n', new[] { prefix, segments[0] }.Where(part => part.Length > 0));
        var text = TranscriptComposer.Compose(segments, screenshots.Select(screenshot => screenshot.Path).ToList(), _dictionary, _settings.SpokenCommands);
        return _stopPhrase is null ? text : _stopPhrase.TrimFrom(text);
    }

    /// <summary>
    /// Re-transcribes the audio since the last committed point as often as the engine keeps up.
    /// Once that chunk is long enough and ends in a pause, its text is committed and later passes
    /// start after it, so each pass stays short no matter how long the dictation runs.
    /// </summary>
    private async Task RunPreviewAsync(CancellationToken cancellationToken)
    {
        long lastEnd = -1;
        var chunkSegment = -1;
        long chunkStart = 0;
        var committed = string.Empty;
        try
        {
            while (true)
            {
                await Task.Delay(PreviewPollInterval, cancellationToken);
                long segmentStart;
                int screenshotCount;
                lock (_sync)
                {
                    screenshotCount = _screenshots.Count;
                    segmentStart = screenshotCount > 0 ? _screenshots[^1].Offset : 0;
                }

                if (screenshotCount != chunkSegment)
                {
                    chunkSegment = screenshotCount;
                    chunkStart = segmentStart;
                    committed = string.Empty;
                }

                var end = Recording.Length;
                if (end == lastEnd || Recording.ToDuration(end - chunkStart) < PreviewMinimumAudio)
                {
                    continue;
                }

                var started = Stopwatch.GetTimestamp();
                var raw = await TranscribeRangeAsync(chunkStart, end, verbose: false, cancellationToken);
                lastEnd = end;
                var text = Polish(raw);
                if (_stopPhrase is not null && _stopPhrase.IsIn(text))
                {
                    text = _stopPhrase.TrimFrom(text);
                    if (Interlocked.Exchange(ref _stopPhraseRaised, 1) == 0) StopPhraseHeard?.Invoke();
                }

                var preview = JoinPreview(committed, text);
                if (ShouldCommitChunk(chunkStart, end))
                {
                    committed = preview;
                    chunkStart = end;
                }

                lock (_sync)
                {
                    // A screenshot taken during this pass started a new segment; this text belongs to the old one.
                    if (_screenshots.Count != screenshotCount)
                    {
                        continue;
                    }

                    _currentPreview = preview;
                }

                if (_settings.LivePreview) PreviewChanged?.Invoke(GetPreview());

                var remaining = PreviewMinimumPeriod - Stopwatch.GetElapsedTime(started);
                if (remaining > TimeSpan.Zero)
                {
                    await Task.Delay(remaining, cancellationToken);
                }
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

    /// <summary>Filters, corrects, and applies spoken commands to recognized text, as the final pass does.</summary>
    private string Polish(string raw)
    {
        var text = TranscriptFilter.TryGetPasteableText(raw, out var filtered) ? _dictionary.Apply(filtered) : string.Empty;
        return _settings.SpokenCommands ? SpokenCommands.Apply(text) : text;
    }

    private bool ShouldCommitChunk(long start, long end)
    {
        var duration = Recording.ToDuration(end - start);
        if (duration >= PreviewForceCommit)
        {
            return true;
        }

        if (duration < PreviewCommitAfter)
        {
            return false;
        }

        // Cut only where the speaker paused, so the next pass does not start mid-word.
        var tailStart = Math.Max(start, end - Recording.ToBytes(PreviewPauseLength));
        var tailLevel = Recording.GetLevel(tailStart, end);
        return tailLevel < Recording.GetLevel(start, end) * PreviewPauseRatio;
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

    /// <summary>Uppercases the first word's first letter, skipping leading punctuation such as "...".</summary>
    private static string Capitalize(string text)
    {
        var i = 0;
        while (i < text.Length && !char.IsLetterOrDigit(text[i])) i++;
        return i < text.Length ? text[..i] + char.ToUpper(text[i]) + text[(i + 1)..] : text;
    }

    private static string JoinPreview(params string[] parts) => string.Join(' ', parts.Where(part => part.Length > 0));

    public void Dispose()
    {
        _previewCancellation.Cancel();
        _previewCancellation.Dispose();
        Recording.Dispose();
    }
}
