using WindowsPtt.Config;
using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class TranscriptDictionaryTests
{
    private static TranscriptDictionary Dictionary(params (string Heard, string Replacement)[] rules) =>
        new(rules.Select(rule => new DictionaryEntry { Heard = rule.Heard, Replacement = rule.Replacement }));

    [Fact]
    public void ReplacesWholePhrasesIgnoringCaseAndSpacing()
    {
        var dictionary = Dictionary(("cloud code", "Claude Code"));

        Assert.Equal("Open Claude Code, then Claude Code again.", dictionary.Apply("Open cloud  code, then Cloud Code again."));
    }

    [Fact]
    public void LeavesPartialWordMatchesAlone()
    {
        var dictionary = Dictionary(("cat", "Kat"));

        Assert.Equal("concatenate the Kat", dictionary.Apply("concatenate the cat"));
    }

    [Fact]
    public void PrefersLongerPhrasesAndNeverRewritesAReplacement()
    {
        var dictionary = Dictionary(("murmur", "MurmurKey"), ("murmur key", "MurmurKey"), ("MurmurKey", "wrong"));

        Assert.Equal("MurmurKey and MurmurKey", dictionary.Apply("murmur key and murmur"));
    }

    [Fact]
    public void EmptyReplacementRemovesTheWord()
    {
        var dictionary = Dictionary(("um", ""));

        Assert.Equal("so I think this works", dictionary.Apply("so um I think um this works"));
    }
}
