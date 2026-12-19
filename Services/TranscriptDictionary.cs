using System.Text.RegularExpressions;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

/// <summary>
/// User-defined corrections for words the recognizer commonly gets wrong. Each rule replaces a
/// heard phrase with its written form: whole words only, case-insensitive, in one pass, so the
/// output of one rule is never rewritten by another. Longer phrases win over shorter overlaps.
/// </summary>
public sealed class TranscriptDictionary
{
    private readonly Regex? _pattern;
    private readonly Dictionary<string, string> _replacements = new(StringComparer.OrdinalIgnoreCase);

    public TranscriptDictionary(IEnumerable<DictionaryEntry> entries)
    {
        foreach (var entry in entries)
        {
            var heard = NormalizeSpaces(entry.Heard);
            if (heard.Length > 0)
            {
                _replacements[heard] = entry.Replacement.Trim();
            }
        }

        if (_replacements.Count == 0)
        {
            return;
        }

        var alternatives = _replacements.Keys
            .OrderByDescending(key => key.Length)
            .ThenBy(key => key, StringComparer.Ordinal)
            .Select(key => string.Join(@"\s+", key.Split(' ').Select(Regex.Escape)));
        _pattern = new Regex(
            $@"(?<![\p{{L}}\p{{N}}])(?:{string.Join('|', alternatives)})(?![\p{{L}}\p{{N}}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    public static TranscriptDictionary Empty { get; } = new([]);

    public string Apply(string text)
    {
        if (_pattern is null || string.IsNullOrEmpty(text))
        {
            return text;
        }

        var replaced = _pattern.Replace(text, match => _replacements[NormalizeSpaces(match.Value)]);
        return NormalizeSpaces(replaced);
    }

    private static string NormalizeSpaces(string value) => Regex.Replace(value, @"\s+", " ").Trim();
}
