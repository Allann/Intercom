using Intercom.Speech;
using Xunit;

namespace Intercom.App.Tests.Speech;

public class SpeechVoiceTests
{
    [Theory]
    [InlineData(null, "bm_fable")]
    [InlineData("a voice from an older version", "bm_fable")]
    [InlineData("af_heart", "af_heart")]
    [InlineData("windows", "windows")]
    public void FindOrDefault_ReturnsKnownVoiceOrFable(string? id, string expected) =>
        Assert.Equal(expected, SpeechVoice.FindOrDefault(id).Id);

    [Fact]
    public void All_HasUniqueReadableVoices()
    {
        Assert.Equal(SpeechVoice.All.Count, SpeechVoice.All.Select(voice => voice.Id).Distinct().Count());
        Assert.Contains(new SpeechVoice("bm_fable", "Fable · British man"), SpeechVoice.All);
    }
}
