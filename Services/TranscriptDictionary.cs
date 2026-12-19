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
    public const string Separator = "->";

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

    /// <summary>Parses one rule per line, written as <c>heard -> replacement</c>. Blank lines and lines starting with # are skipped.</summary>
    public static List<DictionaryEntry> Parse(string text, out IReadOnlyList<string> errors)
    {
        var entries = new List<DictionaryEntry>();
        var problems = new List<string>();
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var separator = line.IndexOf(Separator, StringComparison.Ordinal);
            var heard = separator < 0 ? string.Empty : NormalizeSpaces(line[..separator]);
            if (heard.Length == 0)
            {
                problems.Add($"Line {i + 1}: write rules as \"heard {Separator} replacement\".");
                continue;
            }

            entries.Add(new DictionaryEntry { Heard = heard, Replacement = line[(separator + Separator.Length)..].Trim() });
        }

        errors = problems;
        return entries;
    }

    public static string Format(IEnumerable<DictionaryEntry> entries)
    {
        return string.Join(Environment.NewLine, entries.Select(entry => $"{entry.Heard} {Separator} {entry.Replacement}".TrimEnd()));
    }

    private static string NormalizeSpaces(string value) => Regex.Replace(value, @"\s+", " ").Trim();
}
