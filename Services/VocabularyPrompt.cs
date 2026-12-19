using System.Text.RegularExpressions;
using WindowsPtt.Config;

namespace WindowsPtt.Services;

/// <summary>
/// Builds the prompt Whisper reads before each clip, listing names and terms the user expects so
/// they are spelled the user's way: the vocabulary list plus every dictionary replacement.
/// </summary>
public static class VocabularyPrompt
{
    // Whisper keeps only about 224 prompt tokens; stay well under so the list is not cut mid-word.
    public const int MaxLength = 600;

    public static string Build(IEnumerable<string> vocabulary, IEnumerable<DictionaryEntry> dictionary)
    {
        var terms = vocabulary.Concat(dictionary.Select(entry => entry.Replacement))
            .Select(Clean)
            .Where(term => term.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var prompt = string.Empty;
        foreach (var term in terms)
        {
            var next = prompt.Length == 0 ? term : $"{prompt}, {term}";
            if (next.Length + 1 > MaxLength) break;
            prompt = next;
        }

        return prompt.Length == 0 ? prompt : prompt + ".";
    }

    /// <summary>Splits text typed in Settings into terms: commas or line breaks separate them.</summary>
    public static List<string> ParseTerms(string text) =>
        text.Split([',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Select(Clean)
            .Where(term => term.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    // Quotes are dropped so the prompt can be passed safely on the whisper-cli command line.
    private static string Clean(string term) => Regex.Replace(term.Replace("\"", string.Empty, StringComparison.Ordinal), @"\s+", " ").Trim(' ', ',', '.');
}
