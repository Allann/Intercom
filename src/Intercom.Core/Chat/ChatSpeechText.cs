namespace Intercom.Chat;

public static class ChatSpeechText
{
    /// <summary>What is read aloud for a message: the text without its
    /// formatting syntax, and an announcement when it is an image.</summary>
    public static string For(ChatMessage message)
    {
        var text = ChatMarkdown.Parse(message.Text).SpeechText;
        if (message.ContentKind != ChatContentKind.Image) return text;
        return string.IsNullOrWhiteSpace(text) ? "Sent an image" : $"Sent an image. {text}";
    }
}
