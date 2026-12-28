using Intercom.Chat;
using Intercom.ControlChannel;
using Windows.Graphics.Imaging;
using Xunit;

namespace Intercom.App.Tests.Chat;

public sealed class RichChatServiceTests
{
    /// <summary>The receiver examines an image after the last frame returns.</summary>
    static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition(), "The expected state was not reached in time.");
    }

    [Fact]
    public async Task TypingSignal_IsEphemeralAndExpiresWithoutBecomingAMessage()
    {
        var now = new DateTimeOffset(2026, 7, 30, 12, 0, 0, TimeSpan.Zero);
        var (senderTransport, receiverTransport) = LinkedChatTransport.CreatePair();
        var sender = new RichChatService(senderTransport, clock: () => now);
        var receiver = new RichChatService(receiverTransport, clock: () => now);

        await sender.SetTypingAsync(true, CancellationToken.None);

        Assert.True(receiver.IsPeerTyping);
        Assert.Empty(receiver.Conversation.Messages);

        now += TimeSpan.FromSeconds(6);
        receiver.Tick();

        Assert.False(receiver.IsPeerTyping);
        Assert.Empty(receiver.Conversation.Messages);
    }

    [Fact]
    public async Task SendingText_ClearsTypingAndEnforcesMessageLimit()
    {
        var (senderTransport, receiverTransport) = LinkedChatTransport.CreatePair();
        var sender = new RichChatService(senderTransport);
        var receiver = new RichChatService(receiverTransport);
        await sender.SetTypingAsync(true, CancellationToken.None);

        await sender.SendTextAsync("hello 👋", CancellationToken.None);

        Assert.False(receiver.IsPeerTyping);
        Assert.Equal("hello 👋", Assert.Single(receiver.Conversation.Messages).Text);
        await Assert.ThrowsAsync<ArgumentException>(() => sender.SendTextAsync(new string('x', 4001), CancellationToken.None));
    }

    [Fact]
    public async Task SendImageAsync_ReassemblesValidatesProgressAndDeliversOnlyWhenComplete()
    {
        var (senderTransport, receiverTransport) = LinkedChatTransport.CreatePair();
        var sender = new RichChatService(senderTransport);
        var receiver = new RichChatService(receiverTransport);
        await using var sourceStream = new MemoryStream(
            await TestImages.EncodeAsync(BitmapEncoder.PngEncoderId, TestImages.Noise(1200, 800), 1200, 800));
        var image = await ChatImageOptimizer.OptimizeAsync(sourceStream, CancellationToken.None);
        var bytes = image.Bytes;
        var receivingProgress = new List<double>();
        receiver.Conversation.MessageUpdated += message =>
        {
            if (message.TransferState == ChatTransferState.Receiving) receivingProgress.Add(message.TransferProgress);
        };

        var sent = await sender.SendImageAsync(image, "**Holiday** photo", CancellationToken.None);
        await WaitUntilAsync(() => sender.Conversation.Messages.Single().TransferState == ChatTransferState.Delivered);

        var received = Assert.Single(receiver.Conversation.Messages);
        Assert.Equal(ChatContentKind.Image, received.ContentKind);
        Assert.Equal("**Holiday** photo", received.Text);
        Assert.Equal(bytes, received.Image!.Bytes);
        Assert.Equal(ChatTransferState.Delivered, received.TransferState);
        Assert.Equal(ChatDeliveryState.Delivered, sender.Conversation.Messages.Single().DeliveryState);
        Assert.Contains(receivingProgress, progress => progress > 0 && progress < 1);
        Assert.Equal(sent.MessageId, received.MessageId);
    }

    [Fact]
    public async Task CompletedTransfer_WithBytesThatAreNotTheDeclaredImage_IsRejected()
    {
        var (senderTransport, receiverTransport) = LinkedChatTransport.CreatePair();
        var sender = new RichChatService(senderTransport);
        var receiver = new RichChatService(receiverTransport);

        await sender.SendImageAsync(new OptimizedChatImage(new byte[70_000], 1024, 768, ChatImageFormat.Jpeg), "", CancellationToken.None);
        await WaitUntilAsync(() => sender.Conversation.Messages.Single().TransferState == ChatTransferState.Failed);

        var received = Assert.Single(receiver.Conversation.Messages);
        Assert.Equal(ChatTransferState.Failed, received.TransferState);
        Assert.Null(received.Image);
        Assert.Equal(ChatTransferState.Failed, sender.Conversation.Messages.Single().TransferState);
        Assert.Equal(ChatDeliveryState.Undelivered, sender.Conversation.Messages.Single().DeliveryState);
    }

    [Fact]
    public async Task RecipientCancellation_IsVisibleToSenderAndAllowsManualResend()
    {
        var senderTransport = new LinkedChatTransport();
        var receiverTransport = new LinkedChatTransport();
        senderTransport.Link(receiverTransport);
        receiverTransport.Link(senderTransport);
        var sender = new RichChatService(senderTransport);
        var receiver = new RichChatService(receiverTransport);
        receiver.IncomingImageStarted += id => receiver.CancelImageAsync(id, CancellationToken.None).GetAwaiter().GetResult();

        var sent = await sender.SendImageAsync(
            new OptimizedChatImage(new byte[100_000], 1024, 768, ChatImageFormat.Jpeg), "", CancellationToken.None);

        Assert.Equal(ChatTransferState.RecipientCancelled, sender.Conversation.Messages.Single().TransferState);
        Assert.Equal(ChatDeliveryState.Undelivered, sender.Conversation.Messages.Single().DeliveryState);
        Assert.Equal(sent.MessageId, sender.Conversation.Messages.Single().MessageId);
    }

    [Fact]
    public async Task OlderPeer_KeepsTextButDisablesImagesAndTyping()
    {
        var transport = new LinkedChatTransport { RemoteCapabilities = Intercom.ControlChannel.Capability.Text };
        var service = new RichChatService(transport);

        await service.SetTypingAsync(true, CancellationToken.None);
        await service.SendTextAsync("plain text still works", CancellationToken.None);

        Assert.False(service.SupportsTyping);
        Assert.False(service.SupportsImages);
        Assert.Equal(1, transport.SendCount);
        await Assert.ThrowsAsync<NotSupportedException>(() => service.SendImageAsync(
            new OptimizedChatImage([1], 1, 1, ChatImageFormat.Jpeg), "", CancellationToken.None));
    }

    [Fact]
    public async Task RecipientCancellationDuringAPart_StopsTheTransfer()
    {
        var (senderTransport, receiverTransport) = LinkedChatTransport.CreatePair();
        var sender = new RichChatService(senderTransport);
        var receiver = new RichChatService(receiverTransport);
        var parts = 0;
        senderTransport.Sending += frame =>
        {
            if (frame.Type != Intercom.ControlChannel.ControlMessageType.ChatImageChunk || ++parts != 2) return;
            receiver.CancelImageAsync(frame.CorrelationId!.Value, CancellationToken.None).GetAwaiter().GetResult();
        };

        await sender.SendImageAsync(new OptimizedChatImage(new byte[500_000], 1024, 768, ChatImageFormat.Jpeg), "", CancellationToken.None);

        Assert.Equal(2, parts);
        Assert.Equal(ChatTransferState.RecipientCancelled, sender.Conversation.Messages.Single().TransferState);
        Assert.Equal(ChatTransferState.Cancelled, receiver.Conversation.Messages.Single().TransferState);
        Assert.False(sender.IsSendingImage);
    }

    [Fact]
    public async Task ConnectionDropDuringAPart_KeepsTheImageFailed()
    {
        var transport = new LinkedChatTransport();
        var service = new RichChatService(transport);
        transport.Sending += frame =>
        {
            if (frame.Type == Intercom.ControlChannel.ControlMessageType.ChatImageChunk) transport.Drop();
        };

        await service.SendImageAsync(new OptimizedChatImage(new byte[500_000], 1024, 768, ChatImageFormat.Jpeg), "", CancellationToken.None);

        var message = service.Conversation.Messages.Single();
        Assert.Equal(ChatTransferState.Failed, message.TransferState);
        Assert.True(message.CanResend);
    }

    [Fact]
    public async Task CancelAfterTheImageArrived_KeepsTheImage()
    {
        var (senderTransport, receiverTransport) = LinkedChatTransport.CreatePair();
        var sender = new RichChatService(senderTransport);
        var receiver = new RichChatService(receiverTransport);
        using var source = new MemoryStream(
            await TestImages.EncodeAsync(BitmapEncoder.PngEncoderId, TestImages.Noise(20, 10), 20, 10));
        var arrived = new TaskCompletionSource<ChatMessage>();
        receiver.MessageReceived += arrived.SetResult;
        await sender.SendImageAsync(await ChatImageOptimizer.OptimizeAsync(source, CancellationToken.None), "", CancellationToken.None);
        var message = await arrived.Task.WaitAsync(TimeSpan.FromSeconds(10));

        await receiver.CancelImageAsync(message.MessageId, CancellationToken.None);

        Assert.Equal(ChatTransferState.Delivered, receiver.Conversation.Messages.Single().TransferState);
    }

    [Theory]
    [InlineData(ChatMessageDirection.Sent, ChatTransferState.Sending, ChatDeliveryState.Pending, "sending… 40%")]
    [InlineData(ChatMessageDirection.Received, ChatTransferState.Receiving, ChatDeliveryState.Pending, "receiving… 40%")]
    [InlineData(ChatMessageDirection.Received, ChatTransferState.Delivered, ChatDeliveryState.Delivered, "received")]
    [InlineData(ChatMessageDirection.Sent, ChatTransferState.Delivered, ChatDeliveryState.Delivered, "delivered")]
    [InlineData(ChatMessageDirection.Sent, ChatTransferState.RecipientCancelled, ChatDeliveryState.Undelivered, "recipient cancelled")]
    [InlineData(ChatMessageDirection.Sent, ChatTransferState.Cancelled, ChatDeliveryState.Undelivered, "cancelled")]
    [InlineData(ChatMessageDirection.Received, ChatTransferState.Failed, ChatDeliveryState.Undelivered, "image not received")]
    [InlineData(ChatMessageDirection.Sent, ChatTransferState.None, ChatDeliveryState.Pending, "sending…")]
    [InlineData(ChatMessageDirection.Sent, ChatTransferState.None, ChatDeliveryState.Undelivered, "undelivered")]
    public void StatusText_DescribesTheMessage(ChatMessageDirection direction, ChatTransferState transfer, ChatDeliveryState delivery, string expected)
    {
        var message = new ChatMessage
        {
            MessageId = Guid.NewGuid(), Direction = direction, Text = "", Timestamp = default, DeliveryState = delivery,
            ContentKind = ChatContentKind.Image, TransferState = transfer, TransferProgress = 0.4,
        };

        Assert.Equal(expected, message.StatusText);
    }

    [Fact]
    public async Task SenderCanCancelAnImageTransferInProgress()
    {
        var (senderTransport, receiverTransport) = LinkedChatTransport.CreatePair();
        var sender = new RichChatService(senderTransport);
        _ = new RichChatService(receiverTransport);
        var cancelled = false;
        senderTransport.Sending += frame =>
        {
            if (cancelled || frame.Type != Intercom.ControlChannel.ControlMessageType.ChatImageChunk) return;
            cancelled = true;
            sender.CancelOutgoingImageAsync(frame.CorrelationId!.Value, CancellationToken.None).GetAwaiter().GetResult();
        };

        await sender.SendImageAsync(new OptimizedChatImage(new byte[150_000], 1024, 768, ChatImageFormat.Jpeg), "", CancellationToken.None);

        Assert.Equal(ChatTransferState.Cancelled, sender.Conversation.Messages.Single().TransferState);
        Assert.Equal(ChatDeliveryState.Undelivered, sender.Conversation.Messages.Single().DeliveryState);
    }

    [Fact]
    public void TypingFrames_IgnoreMalformedPayloads_AndOnlyReportStateTransitions()
    {
        var transport = new LinkedChatTransport();
        var service = new RichChatService(transport);
        var changes = new List<bool>();
        service.PeerTypingChanged += changes.Add;

        transport.Receive(new ControlFrame { Type = ControlMessageType.ChatTyping, MessageId = Guid.NewGuid(), Payload = [] });
        transport.Receive(new ControlFrame { Type = ControlMessageType.ChatTyping, MessageId = Guid.NewGuid(), Payload = [1] });
        transport.Receive(new ControlFrame { Type = ControlMessageType.ChatTyping, MessageId = Guid.NewGuid(), Payload = [1] });
        transport.Receive(new ControlFrame { Type = ControlMessageType.ChatTyping, MessageId = Guid.NewGuid(), Payload = [0] });

        Assert.Equal([true, false], changes);
        Assert.False(service.IsPeerTyping);
    }

    [Fact]
    public void UnrelatedAndMalformedChatFrames_DoNotCreateMessages()
    {
        var transport = new LinkedChatTransport();
        var service = new RichChatService(transport);
        var received = 0;
        service.MessageReceived += _ => received++;

        transport.Receive(new ControlFrame { Type = ControlMessageType.Presence, MessageId = Guid.NewGuid(), Payload = [] });
        transport.Receive(new ControlFrame { Type = ControlMessageType.Chat, MessageId = Guid.NewGuid(), Payload = [] });

        Assert.Empty(service.Conversation.Messages);
        Assert.Equal(0, received);
    }

    [Fact]
    public async Task ConnectionDrop_FailsPendingTextAndImage_AndStopsTyping()
    {
        var transport = new LinkedChatTransport();
        transport.AutoConfirmDelivery = false;
        var service = new RichChatService(transport);
        var typingChanges = new List<bool>();
        service.PeerTypingChanged += typingChanges.Add;

        transport.Receive(new ControlFrame { Type = ControlMessageType.ChatTyping, MessageId = Guid.NewGuid(), Payload = [1] });
        await service.SendTextAsync("pending", CancellationToken.None);
        await service.SendImageAsync(
            new OptimizedChatImage([1, 2, 3], 1, 1, ChatImageFormat.Png), "pending image", CancellationToken.None);
        var incomingId = Guid.NewGuid();
        transport.Receive(ChatImageFrameCodec.Start(
            new OptimizedChatImage([4, 5, 6], 1, 1, ChatImageFormat.Png), "incoming image", incomingId));
        var postDropUpdates = 0;
        service.Conversation.MessageUpdated += message =>
        {
            if (message.MessageId == incomingId) postDropUpdates++;
        };

        transport.Drop();
        postDropUpdates = 0;
        transport.Receive(ChatImageFrameCodec.Chunk(incomingId, 0, [4]));

        Assert.False(service.IsPeerTyping);
        Assert.Equal([true, false], typingChanges);
        Assert.All(service.Conversation.Messages.Where(message => message.Direction == ChatMessageDirection.Sent),
            message => Assert.Equal(ChatDeliveryState.Undelivered, message.DeliveryState));
        Assert.All(service.Conversation.Messages.Where(message => message.ContentKind == ChatContentKind.Image && message.Direction == ChatMessageDirection.Sent),
            image => Assert.Equal(ChatTransferState.Failed, image.TransferState));
        Assert.Equal(0, postDropUpdates);
        Assert.Equal(ChatTransferState.Failed, service.Conversation.Messages.Single(message => message.MessageId == incomingId).TransferState);
    }

    [Fact]
    public async Task ConnectionDrop_DoesNotChangeAnImageThatWasCancelledBefore()
    {
        var transport = new LinkedChatTransport();
        var service = new RichChatService(transport);
        var incomingId = Guid.NewGuid();
        transport.Receive(ChatImageFrameCodec.Start(new OptimizedChatImage([4, 5, 6], 1, 1, ChatImageFormat.Png), "", incomingId));
        await service.CancelImageAsync(incomingId, CancellationToken.None);

        transport.Drop();

        Assert.Equal(ChatTransferState.Cancelled, service.Conversation.Messages.Single().TransferState);
    }

    [Fact]
    public async Task SendTextAsync_SendsLineBreaksThatOlderVersionsUnderstand()
    {
        var (senderTransport, receiverTransport) = LinkedChatTransport.CreatePair();
        var sender = new RichChatService(senderTransport);
        var receiver = new RichChatService(receiverTransport);

        // A WinUI TextBox separates its lines with a carriage return.
        await sender.SendTextAsync("- milk\r- bread", CancellationToken.None);

        Assert.Equal("- milk\n- bread", receiver.Conversation.Messages.Single().Text);
    }

    [Fact]
    public async Task FailedTypingSignal_DoesNotLoseTheMessageOrBlockImages()
    {
        var transport = new LinkedChatTransport();
        var service = new RichChatService(transport);
        var image = new OptimizedChatImage([1], 1, 1, ChatImageFormat.Png);
        await service.SetTypingAsync(true, CancellationToken.None);
        transport.Sending += frame => { if (frame.Type == ControlMessageType.ChatTyping) throw new IOException("offline"); };

        await service.SendImageAsync(image, "", CancellationToken.None);

        Assert.Single(service.Conversation.Messages);
        await service.SendImageAsync(image, "", CancellationToken.None);
    }

    [Fact]
    public async Task IsSendingImage_IsTrueOnlyDuringTheTransfer()
    {
        var transport = new LinkedChatTransport();
        var service = new RichChatService(transport);
        var duringTransfer = false;
        transport.Sending += _ => duringTransfer |= service.IsSendingImage;

        await service.SendImageAsync(new OptimizedChatImage([1], 1, 1, ChatImageFormat.Png), "", CancellationToken.None);

        Assert.True(duringTransfer);
        Assert.False(service.IsSendingImage);
    }
}

sealed class LinkedChatTransport : IChatTransport
{
    public LinkedChatTransport? Peer { get; private set; }
    public Intercom.ControlChannel.Capability RemoteCapabilities { get; set; } =
        Intercom.ControlChannel.Capability.Text | Intercom.ControlChannel.Capability.ChatMarkdown
        | Intercom.ControlChannel.Capability.ChatImages | Intercom.ControlChannel.Capability.ChatTyping;
    public int SendCount { get; private set; }
    public bool AutoConfirmDelivery { get; set; } = true;
    public event Action<Intercom.ControlChannel.ControlFrame>? Sending;
    public event Action<Intercom.ControlChannel.ControlFrame>? FrameReceived;
    public event Action<Guid>? DeliveryConfirmed;
    public event Action? ConnectionDropped;

    public Task SendAsync(Intercom.ControlChannel.ControlFrame frame, CancellationToken cancellationToken)
    {
        SendCount++;
        Sending?.Invoke(frame);
        Peer?.FrameReceived?.Invoke(frame);
        if (AutoConfirmDelivery) DeliveryConfirmed?.Invoke(frame.MessageId);
        return Task.CompletedTask;
    }

    public void Link(LinkedChatTransport peer) => Peer = peer;
    public void Receive(Intercom.ControlChannel.ControlFrame frame) => FrameReceived?.Invoke(frame);
    public void Drop() => ConnectionDropped?.Invoke();

    public static (LinkedChatTransport A, LinkedChatTransport B) CreatePair()
    {
        var a = new LinkedChatTransport();
        var b = new LinkedChatTransport();
        a.Link(b);
        b.Link(a);
        return (a, b);
    }
}
