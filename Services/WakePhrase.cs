using System.Text.RegularExpressions;

namespace WindowsPtt.Services;

/// <summary>
/// Finds a spoken phrase, such as "start transcription", in recognized text while tolerating how
/// Whisper renders speech: any capitalization and punctuation, a word split or merged ("murmur
/// key" for "MurmurKey"), and a small misspelling in a longer word ("transcribing"). A different
/// word is not accepted: "restart" does not match "start".
/// </summary>
public sealed class WakePhrase
{
    public const string DefaultStart = "start transcription";
    public const string DefaultStop = "stop transcription";

    private static readonly Regex Word = new(@"[\p{L}\p{N}]+(?:'[\p{L}]+)?", RegexOptions.CultureInvariant);
    private static readonly Regex TrailingPunctuation = new(@"^[\s.,!?;:]*", RegexOptions.CultureInvariant);

    private readonly string[] _words;
    private readonly string _joined;

    public WakePhrase(string phrase)
    {
        _words = Word.Matches(phrase).Select(match => Normalize(match.Value)).ToArray();
        _joined = string.Concat(_words);
    }

    public bool IsEmpty => _words.Length == 0;

    /// <summary>Finds the phrase; <paramref name="after"/> is whatever was said after it.</summary>
    public bool TryFind(string text, out string after)
    {
        if (TryLocate(text, out _, out var end))
        {
            after = text[(end + TrailingPunctuation.Match(text[end..]).Length)..].Trim();
            return true;
        }

        after = string.Empty;
        return false;
    }

    public bool IsIn(string text) => TryLocate(text, out _, out _);

    /// <summary>Drops the phrase and anything said after it.</summary>
    public string TrimFrom(string text) =>
        TryLocate(text, out var start, out _) ? text[..start].TrimEnd().TrimEnd(',', ';', ':').TrimEnd() : text;

    private bool TryLocate(string text, out int start, out int end)
    {
        start = end = 0;
        if (IsEmpty) return false;
        var words = Word.Matches(text).ToArray();
        for (var first = 0; first < words.Length; first++)
        {
            // Same word count, or one more or fewer when Whisper split or merged a word. When
            // several match here, the closest wins, so "hey murmur key" takes all three words.
            var best = 0;
            var bestDistance = int.MaxValue;
            foreach (var count in new[] { _words.Length, _words.Length - 1, _words.Length + 1 })
            {
                if (count < 1 || first + count > words.Length) continue;
                var candidate = words.Skip(first).Take(count).Select(match => Normalize(match.Value)).ToArray();
                var distance = Distance(string.Concat(candidate), _joined);
                if (distance < bestDistance && Matches(candidate))
                {
                    best = count;
                    bestDistance = distance;
                }
            }

            if (best > 0)
            {
                start = words[first].Index;
                var last = words[first + best - 1];
                end = last.Index + last.Length;
                return true;
            }
        }

        return false;
    }

    private bool Matches(string[] candidate)
    {
        if (candidate.Length == _words.Length)
        {
            return candidate.Zip(_words).All(pair => Similar(pair.First, pair.Second));
        }

        // A split or merged word: compare the letters as one run, more strictly.
        return Distance(string.Concat(candidate), _joined) <= _joined.Length / 8;
    }

    /// <summary>
    /// About one letter in four may differ, or one in three when the word starts the same way
    /// ("transcribing" for "transcription"), which keeps "restart" from passing for "start".
    /// </summary>
    private static bool Similar(string heard, string expected)
    {
        var distance = Distance(heard, expected);
        var prefix = Math.Min(3, expected.Length);
        var samePrefix = heard.Length >= prefix && string.CompareOrdinal(heard, 0, expected, 0, prefix) == 0;
        return distance <= expected.Length / 4 || (samePrefix && distance <= expected.Length / 3);
    }

    private static string Normalize(string word) => word.Replace("'", string.Empty, StringComparison.Ordinal).ToLowerInvariant();

    /// <summary>Levenshtein edit distance.</summary>
    private static int Distance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        var current = new int[b.Length + 1];
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var substitution = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j] + 1, current[j - 1] + 1));
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
