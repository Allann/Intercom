namespace Intercom.Chat;

/// <summary>Which side of the conversation a <see cref="ChatMessage"/> came
/// from.</summary>
public enum ChatMessageDirection
{
    Sent,
    Received,
}

/// <summary>
/// A sent message's delivery status (issue #24's acceptance criterion: "show
/// per-message delivery state"). ADR-0001: delivery-only confirmation, no
/// read receipt — there is deliberately no "Read" state.
/// <see cref="Received"/> messages are always reported <see cref="Delivered"/>
/// (their arrival IS their delivery — there is nothing further to track).
/// </summary>
public enum ChatDeliveryState
{
    /// <summary>Sent, mechanical Delivered receipt not yet observed.</summary>
    Pending,

    /// <summary>Either the mechanical Delivered receipt arrived (sent
    /// message), or this is a received message (arrival = delivery).</summary>
    Delivered,

    /// <summary>The connection dropped (or the send itself failed) before a
    /// Delivered receipt arrived. Terminal — ADR-0001: no auto-resend; the
    /// user must send the text again as a brand new message.</summary>
    Undelivered,
}

public enum ChatContentKind { Text, Image }

public enum ChatTransferState
{
    None,
    Sending,
    Receiving,
    Delivered,
    Failed,
    Cancelled,
    RecipientCancelled,
}

/// <summary>One chat message in a two-party conversation (issue #24 is not
/// group chat).</summary>
public sealed record ChatMessage
{
    public required Guid MessageId { get; init; }
    public required ChatMessageDirection Direction { get; init; }
    public required string Text { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public required ChatDeliveryState DeliveryState { get; init; }
    public ChatContentKind ContentKind { get; init; } = ChatContentKind.Text;
    public OptimizedChatImage? Image { get; init; }
    public ChatTransferState TransferState { get; init; }
    public double TransferProgress { get; init; }

    public bool CanResend => Direction == ChatMessageDirection.Sent && DeliveryState == ChatDeliveryState.Undelivered;

    public bool IsTransferringImage => ContentKind == ChatContentKind.Image
        && TransferState is ChatTransferState.Sending or ChatTransferState.Receiving;

    public string StatusText => TransferState switch
    {
        ChatTransferState.Sending => $"sending… {ProgressPercent}%",
        ChatTransferState.Receiving => $"receiving… {ProgressPercent}%",
        ChatTransferState.Failed => "image not received",
        ChatTransferState.Cancelled => "cancelled",
        ChatTransferState.RecipientCancelled => "recipient cancelled",
        _ => DeliveryText,
    };

    int ProgressPercent => (int)(TransferProgress * 100);

    string DeliveryText => Direction == ChatMessageDirection.Received ? "received" : DeliveryState switch
    {
        ChatDeliveryState.Pending => "sending…",
        ChatDeliveryState.Delivered => "delivered",
        _ => "undelivered",
    };
}
