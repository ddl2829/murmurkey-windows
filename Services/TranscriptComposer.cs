namespace WindowsPtt.Services;

public static class TranscriptComposer
{
    /// <summary>
    /// Builds the text to paste from audio segments split at screenshot points: each segment's
    /// speech (filtered, dictionary-corrected, then edited by spoken commands) is followed by the screenshot taken at its end.
    /// Returns an empty string when there is neither speech nor a screenshot.
    /// </summary>
    public static string Compose(IReadOnlyList<string> rawSegments, IReadOnlyList<string> screenshotPaths, TranscriptDictionary dictionary, bool spokenCommands = false)
    {
        if (rawSegments.Count != screenshotPaths.Count + 1)
        {
            throw new ArgumentException("There must be exactly one more audio segment than screenshots.", nameof(rawSegments));
        }

        var parts = new List<string>();
        for (var i = 0; i < rawSegments.Count; i++)
        {
            if (TranscriptFilter.TryGetPasteableText(rawSegments[i], out var speech))
            {
                // Commands run per segment, so "scratch that" never reaches back past a screenshot.
                var corrected = dictionary.Apply(speech);
                if (spokenCommands) corrected = SpokenCommands.Apply(corrected);
                if (corrected.Length > 0)
                {
                    parts.Add(corrected);
                }
            }

            if (i < screenshotPaths.Count)
            {
                parts.Add(screenshotPaths[i]);
            }
        }

        return string.Join(' ', parts);
    }
}
