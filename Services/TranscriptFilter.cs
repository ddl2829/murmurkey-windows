using System.Text.RegularExpressions;

namespace WindowsPtt.Services;

public static partial class TranscriptFilter
{
    [GeneratedRegex(@"^\[(?<label>[^\]]+)\]$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BracketedMarkerRegex();

    [GeneratedRegex(@"^\((?<label>[^)]+)\)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ParenthesizedMarkerRegex();

    [GeneratedRegex(@"[\p{L}\p{N}]", RegexOptions.CultureInvariant)]
    private static partial Regex AlphaNumericRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();

    public static bool TryGetPasteableText(string transcript, out string filtered)
    {
        var lines = transcript
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !IsMarkerOnlyLine(line))
            .ToArray();

        filtered = WhitespaceRegex().Replace(string.Join(' ', lines), " ").Trim();
        return !string.IsNullOrWhiteSpace(filtered) && AlphaNumericRegex().IsMatch(filtered);
    }

    private static bool IsMarkerOnlyLine(string line)
    {
        var normalized = line.Trim();
        if (normalized.Length == 0)
        {
            return true;
        }

        var marker = GetMarkerLabel(normalized);
        if (marker is null)
        {
            return false;
        }

        var cleaned = marker.Trim();
        if (cleaned.Length == 0)
        {
            return true;
        }

        return true;
    }

    private static string? GetMarkerLabel(string value)
    {
        var bracketed = BracketedMarkerRegex().Match(value);
        if (bracketed.Success)
        {
            return bracketed.Groups["label"].Value;
        }

        var parenthesized = ParenthesizedMarkerRegex().Match(value);
        return parenthesized.Success ? parenthesized.Groups["label"].Value : null;
    }
}
