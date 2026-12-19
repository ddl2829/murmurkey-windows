using System.Text.RegularExpressions;

namespace WindowsPtt.Services;

/// <summary>
/// The spoken phrases that start and stop hands-free dictation: "start transcription" and
/// "stop transcription". "Transcribing", "dictation", and "dictating" are accepted too, since
/// Whisper does not always hear the noun.
/// </summary>
public static class WakePhrase
{
    private const string Object = @"(?:transcription|transcribing|dictation|dictating)";

    private static readonly Regex Start = new(
        $@"(?<![\p{{L}}\p{{N}}])start\s+{Object}(?![\p{{L}}\p{{N}}])[.,!?;:]*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex Stop = new(
        $@"(?<![\p{{L}}\p{{N}}])stop\s+{Object}(?![\p{{L}}\p{{N}}])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Finds the start phrase; <paramref name="after"/> is whatever was said after it.</summary>
    public static bool TryFindStart(string text, out string after)
    {
        var match = Start.Match(text);
        after = match.Success ? text[(match.Index + match.Length)..].Trim() : string.Empty;
        return match.Success;
    }

    public static bool ContainsStop(string text) => Stop.IsMatch(text);

    /// <summary>Drops the stop phrase and anything said after it.</summary>
    public static string TrimAtStop(string text)
    {
        var match = Stop.Match(text);
        return match.Success ? text[..match.Index].TrimEnd().TrimEnd(',', ';', ':').TrimEnd() : text;
    }
}
