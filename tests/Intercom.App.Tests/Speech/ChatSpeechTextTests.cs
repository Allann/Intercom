using Intercom.Chat;
using Xunit;

namespace Intercom.App.Tests.Speech;

public class ChatSpeechTextTests
{
    [Theory]
    [InlineData(ChatContentKind.Text, "**Dinner** is ready", "Dinner is ready")]
    [InlineData(ChatContentKind.Image, "The *cat*", "Sent an image. The cat")]
    [InlineData(ChatContentKind.Image, "", "Sent an image")]
    public void For_OmitsFormattingAndAnnouncesImages(ChatContentKind kind, string text, string expected)
    {
        var message = new ChatMessage
        {
            MessageId = Guid.NewGuid(),
            Direction = ChatMessageDirection.Received,
            Text = text,
            Timestamp = DateTimeOffset.UnixEpoch,
            DeliveryState = ChatDeliveryState.Delivered,
            ContentKind = kind,
        };

        Assert.Equal(expected, ChatSpeechText.For(message));
    }
}
