using System.Text.RegularExpressions;

namespace WindowsPtt.Services;

public static partial class TranscriptFilter
{
    // Whisper's non-speech annotations, such as [BLANK_AUDIO] or (music), anywhere in a line.
    [GeneratedRegex(@"\[[^\]\r\n]*\]|\([^)\r\n]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex MarkerRegex();

    // Whisper writes a pause as an ellipsis; dictation should read as one continuous stream.
    [GeneratedRegex(@"\.{3,}|…", RegexOptions.CultureInvariant)]
    private static partial Regex PauseRegex();

    [GeneratedRegex(@"\s+([,.!?;:])", RegexOptions.CultureInvariant)]
    private static partial Regex SpaceBeforePunctuationRegex();

    [GeneratedRegex(@"[\p{L}\p{N}]", RegexOptions.CultureInvariant)]
    private static partial Regex AlphaNumericRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    public static bool TryGetPasteableText(string transcript, out string filtered)
    {
        var text = PauseRegex().Replace(MarkerRegex().Replace(transcript, " "), " ");
        text = WhitespaceRegex().Replace(text, " ");
        filtered = SpaceBeforePunctuationRegex().Replace(text, "$1").Trim();
        return AlphaNumericRegex().IsMatch(filtered);
    }
}
