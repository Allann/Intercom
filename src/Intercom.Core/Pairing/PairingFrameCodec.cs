using System.Buffers.Binary;
using Intercom.ControlChannel;

namespace Intercom.Pairing;

/// <summary>One side's promise of a nonce it has not revealed yet. See
/// <see cref="Pairing.PairingCommitment"/> for why this must come first.</summary>
public sealed record PairingCommitmentMessage
{
    /// <summary>32-byte SHA-256 value from <see cref="Pairing.PairingCommitment.Compute"/>.</summary>
    public required byte[] Commitment { get; init; }
    public required Guid PeerId { get; init; }
    public required int ProtocolVersion { get; init; }
    public required PairingIntent Intent { get; init; }
}

/// <summary>One side's nonce reveal
/// (docs/research/pairing-security.md step 1): a fresh nonce, this device's
/// claimed peer ID, the protocol version, and the pairing intent. This is
/// wire/display data, not itself the transcript — <see cref="PairingTranscript"/>
/// combines both sides' worth of this into the canonical byte layout.</summary>
public sealed record PairingNonceMessage
{
    public required PairingNonce Nonce { get; init; }
    public required Guid PeerId { get; init; }
    public required int ProtocolVersion { get; init; }
    public required PairingIntent Intent { get; init; }
}

/// <summary>
/// Wire encode/decode for the pairing ceremony's <see cref="ControlFrame"/>
/// payloads, matching <c>HelloFrameCodec</c>'s fixed-size, big-endian
/// convention. <see cref="ControlMessageType.PairingConfirm"/>,
/// <see cref="ControlMessageType.PairingReject"/>, and
/// <see cref="ControlMessageType.Forgotten"/> all carry empty payloads — the
/// frame's <see cref="ControlFrame.Type"/> alone is the entire signal, so
/// there is nothing else to encode for them.
///
/// <c>PairingCommitment</c> payload layout (fixed 53 bytes, big-endian):
/// <code>
/// [0..32)  Commitment       32-byte SHA-256 value
/// [32..48) PeerId           16-byte GUID
/// [48..52) ProtocolVersion  int32
/// [52..53) Intent           byte
/// </code>
///
/// <c>PairingNonce</c> payload layout (fixed 37 bytes, big-endian):
/// <code>
/// [0..16)  Nonce            16-byte value
/// [16..32) PeerId           16-byte GUID
/// [32..36) ProtocolVersion  int32
/// [36..37) Intent           byte
/// </code>
/// </summary>
public static class PairingFrameCodec
{
    const int NonceOffset = 0;
    const int PeerIdOffset = NonceOffset + PairingNonce.Length;
    const int ProtocolVersionOffset = PeerIdOffset + 16;
    const int IntentOffset = ProtocolVersionOffset + sizeof(int);
    const int PairingNoncePayloadSize = IntentOffset + sizeof(byte);

    public static ControlFrame ToFrame(this PairingNonceMessage message, Guid messageId)
    {
        var payload = new byte[PairingNoncePayloadSize];
        var span = payload.AsSpan();

        message.Nonce.Bytes.CopyTo(span.Slice(NonceOffset, PairingNonce.Length));
        message.PeerId.TryWriteBytes(span.Slice(PeerIdOffset, 16));
        BinaryPrimitives.WriteInt32BigEndian(span.Slice(ProtocolVersionOffset, sizeof(int)), message.ProtocolVersion);
        span[IntentOffset] = (byte)message.Intent;

        return new ControlFrame
        {
            Type = ControlMessageType.PairingNonce,
            MessageId = messageId,
            Payload = payload,
        };
    }

    /// <summary>Throws <see cref="MalformedFrameException"/> on anything but
    /// a well-formed PairingNonce frame — untrusted input, per FrameCodec's
    /// bounds discipline (this decodes bytes received from a not-yet-approved
    /// peer over a PairingOnly connection).</summary>
    public static PairingNonceMessage DecodeNonce(ControlFrame frame)
    {
        if (frame.Type != ControlMessageType.PairingNonce)
        {
            throw new ArgumentException($"Frame is not a PairingNonce frame (type {frame.Type}).", nameof(frame));
        }
        if (frame.Payload.Length != PairingNoncePayloadSize)
        {
            throw new MalformedFrameException(
                $"PairingNonce payload must be exactly {PairingNoncePayloadSize} bytes, got {frame.Payload.Length}.");
        }

        var span = frame.Payload.AsSpan();
        var nonce = new PairingNonce(span.Slice(NonceOffset, PairingNonce.Length).ToArray());
        var peerId = new Guid(span.Slice(PeerIdOffset, 16));
        var protocolVersion = BinaryPrimitives.ReadInt32BigEndian(span.Slice(ProtocolVersionOffset, sizeof(int)));
        var intent = (PairingIntent)span[IntentOffset];

        return new PairingNonceMessage
        {
            Nonce = nonce,
            PeerId = peerId,
            ProtocolVersion = protocolVersion,
            Intent = intent,
        };
    }

    const int CommitmentPeerIdOffset = PairingCommitment.Length;
    const int CommitmentProtocolVersionOffset = CommitmentPeerIdOffset + 16;
    const int CommitmentIntentOffset = CommitmentProtocolVersionOffset + sizeof(int);
    const int PairingCommitmentPayloadSize = CommitmentIntentOffset + sizeof(byte);

    public static ControlFrame ToFrame(this PairingCommitmentMessage message, Guid messageId)
    {
        if (message.Commitment.Length != PairingCommitment.Length)
        {
            throw new ArgumentException(
                $"A pairing commitment must be exactly {PairingCommitment.Length} bytes.", nameof(message));
        }

        var payload = new byte[PairingCommitmentPayloadSize];
        var span = payload.AsSpan();
        message.Commitment.CopyTo(span);
        message.PeerId.TryWriteBytes(span.Slice(CommitmentPeerIdOffset, 16));
        BinaryPrimitives.WriteInt32BigEndian(span.Slice(CommitmentProtocolVersionOffset, sizeof(int)), message.ProtocolVersion);
        span[CommitmentIntentOffset] = (byte)message.Intent;

        return new ControlFrame
        {
            Type = ControlMessageType.PairingCommitment,
            MessageId = messageId,
            Payload = payload,
        };
    }

    /// <summary>Same untrusted-input discipline as <see cref="DecodeNonce"/>.</summary>
    public static PairingCommitmentMessage DecodeCommitment(ControlFrame frame)
    {
        if (frame.Type != ControlMessageType.PairingCommitment)
        {
            throw new ArgumentException($"Frame is not a PairingCommitment frame (type {frame.Type}).", nameof(frame));
        }
        if (frame.Payload.Length != PairingCommitmentPayloadSize)
        {
            throw new MalformedFrameException(
                $"PairingCommitment payload must be exactly {PairingCommitmentPayloadSize} bytes, got {frame.Payload.Length}.");
        }

        var span = frame.Payload.AsSpan();
        return new PairingCommitmentMessage
        {
            Commitment = span[..PairingCommitment.Length].ToArray(),
            PeerId = new Guid(span.Slice(CommitmentPeerIdOffset, 16)),
            ProtocolVersion = BinaryPrimitives.ReadInt32BigEndian(span.Slice(CommitmentProtocolVersionOffset, sizeof(int))),
            Intent = (PairingIntent)span[CommitmentIntentOffset],
        };
    }

    public static ControlFrame ConfirmFrame(Guid messageId) => EmptyFrame(ControlMessageType.PairingConfirm, messageId);

    public static ControlFrame RejectFrame(Guid messageId) => EmptyFrame(ControlMessageType.PairingReject, messageId);

    public static ControlFrame ForgottenFrame(Guid messageId) => EmptyFrame(ControlMessageType.Forgotten, messageId);

    static ControlFrame EmptyFrame(ControlMessageType type, Guid messageId) => new()
    {
        Type = type,
        MessageId = messageId,
        Payload = [],
    };
}
