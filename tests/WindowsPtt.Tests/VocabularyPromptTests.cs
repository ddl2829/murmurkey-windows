using WindowsPtt.Config;
using WindowsPtt.Services;

namespace WindowsPtt.Tests;

public sealed class VocabularyPromptTests
{
    [Fact]
    public void ListsVocabularyThenDictionaryReplacementsOnce()
    {
        var prompt = VocabularyPrompt.Build(
            ["Kubernetes", "Claude Code"],
            [new DictionaryEntry { Heard = "cloud code", Replacement = "claude code" }, new DictionaryEntry { Heard = "um", Replacement = "" }, new DictionaryEntry { Heard = "get hub", Replacement = "GitHub" }]);

        Assert.Equal("Kubernetes, Claude Code, GitHub.", prompt);
    }

    [Fact]
    public void EmptyWhenThereIsNothingToExpect()
    {
        Assert.Equal("", VocabularyPrompt.Build([], [new DictionaryEntry { Heard = "um", Replacement = "" }]));
    }

    [Fact]
    public void StopsAtWholeTermsUnderTheLengthLimit()
    {
        var terms = Enumerable.Range(0, 200).Select(i => $"Term{i:000}").ToList();

        var prompt = VocabularyPrompt.Build(terms, []);

        Assert.True(prompt.Length <= VocabularyPrompt.MaxLength);
        Assert.EndsWith(".", prompt);
        Assert.All(prompt.TrimEnd('.').Split(", "), term => Assert.Matches(@"^Term\d{3}$", term));
    }

    [Fact]
    public void ParsesCommaAndLineSeparatedTermsAndDropsQuotes()
    {
        Assert.Equal(["Kubernetes", "Priya", "Postgre SQL"], VocabularyPrompt.ParseTerms("Kubernetes, \"Priya\"\n Postgre   SQL ,, kubernetes"));
    }
}