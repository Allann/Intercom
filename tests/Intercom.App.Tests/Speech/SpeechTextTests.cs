using Intercom.Speech;
using Xunit;

namespace Intercom.App.Tests.Speech;

public class SpeechTextTests
{
    [Theory]
    [InlineData("Dinner is ready 👍", "Dinner is ready")]
    [InlineData("I ❤️ you 👨‍👩‍👧 all", "I you all")]
    [InlineData("broken \ud83d end", "broken end")]
    [InlineData("Café at 5:45pm, $12!", "Café at 5:45pm, $12!")]
    [InlineData("👍", "")]
    public void RemoveUnspeakable_KeepsOnlyTextTheEngineCanSay(string text, string expected) =>
        Assert.Equal(expected, SpeechText.RemoveUnspeakable(text));

    [Theory]
    [InlineData("Dinner is ready.", true)]
    [InlineData("smørrebrød på Østerbro", true)]
    [InlineData("42", true)]
    [InlineData("你好", false)]
    [InlineData("Hello, Привет", false)]
    [InlineData("!!!", false)]
    [InlineData("", false)]
    public void IsSuitableForEnglishVoice_AcceptsLatinTextOnly(string text, bool expected) =>
        Assert.Equal(expected, SpeechText.IsSuitableForEnglishVoice(text));

    [Fact]
    public void SplitIntoParts_DividesAtSentenceEndsAndKeepsShortSentencesTogether()
    {
        var parts = SpeechText.SplitIntoParts("Hi. Please come to the kitchen! Did you ask Dr. Smith about it? Yes.");

        Assert.Equal(["Hi. Please come to the kitchen!", "Did you ask Dr. Smith about it?", "Yes."], parts);
    }

    [Fact]
    public void SplitIntoParts_LimitsLongSentencesWithoutLosingWords()
    {
        var text = string.Join(' ', Enumerable.Range(0, 300).Select(number => $"word{number}"));

        var parts = SpeechText.SplitIntoParts(text);

        Assert.All(parts, part => Assert.InRange(part.Length, 1, 200));
        Assert.Equal(text, string.Join(' ', parts));
    }

    [Fact]
    public void SplitIntoParts_DividesTextWithoutSpaces()
    {
        var parts = SpeechText.SplitIntoParts(new string('a', 450));

        Assert.Equal([200, 200, 50], parts.Select(part => part.Length));
    }
}
