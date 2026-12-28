namespace Intercom.Chat;

/// <summary>What the direct-chat composer permits at this moment.</summary>
public sealed record ChatComposerState
{
    const int ShowRemainingBelow = 200;

    /// <summary>One connected family member is selected.</summary>
    public bool IsDirectChat { get; init; }
    public bool IsGroup { get; init; }
    public bool PeerSupportsImages { get; init; }
    public bool IsSendingImage { get; init; }
    public bool IsPreparingImage { get; init; }
    public bool HasImage { get; init; }
    public string Text { get; init; } = "";

    public int RemainingCharacters =>
        (HasImage || IsPreparingImage ? RichChatService.MaxCaptionCharacters : RichChatService.MaxMessageCharacters) - Text.Length;

    public bool ShowsRemainingCharacters => RemainingCharacters < ShowRemainingBelow;

    public bool CanAttachImage => IsDirectChat && PeerSupportsImages && !HasImage && !IsPreparingImage;

    public bool CanSend => IsDirectChat && !IsPreparingImage && RemainingCharacters >= 0 && HasSendableContent;

    bool HasSendableContent => HasImage ? PeerSupportsImages && !IsSendingImage : !string.IsNullOrWhiteSpace(Text);

    public string Placeholder
    {
        get
        {
            if (IsGroup) return "Group chat is not supported yet";
            return IsDirectChat && !PeerSupportsImages ? "Text only · peer update required for images" : "Type Markdown…";
        }
    }
}
