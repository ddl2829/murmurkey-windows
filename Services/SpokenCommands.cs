using System.Text;
using System.Text.RegularExpressions;

namespace WindowsPtt.Services;

/// <summary>
/// Editing commands spoken while dictating: "new line" and "new paragraph" break the text, and
/// "scratch that" deletes what was said just before it. Runs after the dictionary, on finished text.
/// </summary>
public static class SpokenCommands
{
    // A command as whole words, with the punctuation Whisper tends to put after it.
    private static readonly Regex Command = new(
        @"(?<![\p{L}\p{N}])(new\s+paragraph|new\s+line|scratch\s+that)(?![\p{L}\p{N}])[.,!?;:]*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string Apply(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var output = new StringBuilder();
        var sentenceStarts = new List<int>();
        var position = 0;
        foreach (Match match in Command.Matches(text))
        {
            output.Append(text, position, match.Index - position);
            position = match.Index + match.Length;
            switch (Regex.Replace(match.Groups[1].Value, @"\s+", " ").ToLowerInvariant())
            {
                case "scratch that":
                    ScratchLast(output);
                    // What follows now begins a sentence; earlier marks past the cut no longer apply.
                    sentenceStarts.RemoveAll(start => start >= output.Length);
                    sentenceStarts.Add(output.Length);
                    break;
                case "new line":
                    TrimSpaces(output);
                    output.Append('\n');
                    break;
                default:
                    TrimSpaces(output);
                    output.Append("\n\n");
                    break;
            }
        }

        output.Append(text, position, text.Length - position);
        foreach (var start in sentenceStarts)
        {
            var letter = start;
            while (letter < output.Length && !char.IsLetterOrDigit(output[letter])) letter++;
            if (letter < output.Length) output[letter] = char.ToUpper(output[letter]);
        }

        return Tidy(output.ToString());
    }

    /// <summary>
    /// Deletes the words spoken before "scratch that": the unfinished sentence if there is one,
    /// otherwise the whole previous sentence or line.
    /// </summary>
    private static void ScratchLast(StringBuilder output)
    {
        TrimSpaces(output);
        while (output.Length > 0 && output[^1] == ',')
        {
            output.Length--;
            TrimSpaces(output);
        }

        var end = output.Length;
        if (end > 0 && IsBoundary(output[end - 1]))
        {
            // Nothing new since the last sentence ended, so remove that whole sentence.
            while (end > 0 && output[end - 1] == '\n') end--;
            if (end > 0 && output[end - 1] is '.' or '!' or '?') end--;
        }

        var start = end;
        while (start > 0 && !IsBoundary(output[start - 1])) start--;
        output.Length = start;
    }

    private static bool IsBoundary(char c) => c is '.' or '!' or '?' or '\n';

    private static void TrimSpaces(StringBuilder output)
    {
        while (output.Length > 0 && output[^1] == ' ') output.Length--;
    }

    /// <summary>Trims each line, drops stray leading punctuation, capitalizes lines after a break, and uses Windows line breaks.</summary>
    private static string Tidy(string text)
    {
        // Lines after a break start a new sentence; the first line keeps the speaker's own casing.
        var lines = text.Split('\n').Select((line, index) =>
        {
            var trimmed = Regex.Replace(line, " {2,}", " ").Trim().TrimStart(',', ';', ':').TrimStart();
            return index > 0 && trimmed.Length > 0 && char.IsLower(trimmed[0]) ? char.ToUpper(trimmed[0]) + trimmed[1..] : trimmed;
        });
        var joined = Regex.Replace(string.Join('\n', lines), @"\n{3,}", "\n\n").Trim('\n');
        return joined.Replace("\n", Environment.NewLine, StringComparison.Ordinal);
    }
}
