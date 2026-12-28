using Intercom.Chat;
using Xunit;

namespace Intercom.App.Tests.Chat;

public sealed class ChatComposerStateTests
{
    static readonly ChatComposerState Ready = new() { IsDirectChat = true, PeerSupportsImages = true, Text = "hello" };

    [Fact]
    public void Text_CanBeSentToOneConnectedPeer()
    {
        Assert.True(Ready.CanSend);
        Assert.False((Ready with { Text = " " }).CanSend);
        Assert.False((Ready with { IsDirectChat = false }).CanSend);
    }

    [Fact]
    public void Image_CanBeSentWithoutACaption()
    {
        Assert.True((Ready with { HasImage = true, Text = "" }).CanSend);
    }

    [Fact]
    public void NothingCanBeSentWhileAnImageIsPrepared()
    {
        var state = Ready with { IsPreparingImage = true };

        Assert.False(state.CanSend);
        Assert.False(state.CanAttachImage);
    }

    [Fact]
    public void DuringAnImageTransfer_OnlyTextCanBeSent()
    {
        var state = Ready with { IsSendingImage = true };

        Assert.True(state.CanSend);
        Assert.False((state with { HasImage = true }).CanSend);
    }

    [Fact]
    public void OlderPeer_AcceptsTextOnly()
    {
        var state = Ready with { PeerSupportsImages = false };

        Assert.True(state.CanSend);
        Assert.False(state.CanAttachImage);
        Assert.False((state with { HasImage = true }).CanSend);
        Assert.Contains("update required", state.Placeholder);
    }

    [Fact]
    public void Placeholder_DoesNotAskForAnUpdateWhenThePeerIsOffline()
    {
        Assert.DoesNotContain("update", new ChatComposerState().Placeholder);
        Assert.Contains("Group chat", new ChatComposerState { IsGroup = true }.Placeholder);
    }

    [Fact]
    public void OnlyOneImageCanBeAttached()
    {
        Assert.True(Ready.CanAttachImage);
        Assert.False((Ready with { HasImage = true }).CanAttachImage);
    }

    [Theory]
    [InlineData(3800, false, 200, false, true)]
    [InlineData(3801, false, 199, true, true)]
    [InlineData(4000, false, 0, true, true)]
    [InlineData(4001, false, -1, true, false)]
    [InlineData(500, true, 0, true, true)]
    [InlineData(501, true, -1, true, false)]
    public void CharacterLimit_DependsOnTheContent(int length, bool hasImage, int remaining, bool shown, bool canSend)
    {
        var state = Ready with { HasImage = hasImage, Text = new string('x', length) };

        Assert.Equal((remaining, shown, canSend), (state.RemainingCharacters, state.ShowsRemainingCharacters, state.CanSend));
    }
}
