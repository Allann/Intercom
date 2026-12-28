using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Intercom.Identity;

namespace Intercom.Pairing;

/// <summary>
/// The hash that binds one side to its pairing nonce before either nonce is
/// revealed (ADR-0002).
///
/// The displayed code has only 1,000,000 values. Without this step, a man in
/// the middle who has seen both real nonces can search for a nonce of its own
/// that makes both PCs show the same code. With it, the attacker must choose
/// every nonce before it sees a real one, so it gets one 1-in-1,000,000 guess
/// per attempt.
///
/// <para>Hashed bytes (all fixed-width, integers big-endian):</para>
/// <code>
/// Label            ASCII "Intercom.Pairing.Commit.v1"
/// ProtocolVersion  int32
/// Intent           byte
/// Spki             32 bytes, the sender's SPKI hash
/// PeerId           16-byte GUID
/// Nonce            16 bytes
/// </code>
/// The sender's SPKI hash is included so that a commitment cannot be copied
/// and used by a different identity.
/// </summary>
public static class PairingCommitment
{
    public const int Length = SHA256.HashSizeInBytes;

    static readonly byte[] Label = Encoding.ASCII.GetBytes("Intercom.Pairing.Commit.v1");

    public static byte[] Compute(SpkiPin senderSpki, PairingNonceMessage reveal)
    {
        Span<byte> version = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(version, reveal.ProtocolVersion);
        Span<byte> peerId = stackalloc byte[16];
        reveal.PeerId.TryWriteBytes(peerId);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Label);
        hash.AppendData(version);
        hash.AppendData([(byte)reveal.Intent]);
        hash.AppendData(senderSpki.Bytes);
        hash.AppendData(peerId);
        hash.AppendData(reveal.Nonce.Bytes);
        return hash.GetHashAndReset();
    }

    public static bool Matches(PairingCommitmentMessage commitment, SpkiPin senderSpki, PairingNonceMessage reveal) =>
        commitment.PeerId == reveal.PeerId
        && commitment.ProtocolVersion == reveal.ProtocolVersion
        && commitment.Intent == reveal.Intent
        && CryptographicOperations.FixedTimeEquals(commitment.Commitment, Compute(senderSpki, reveal));
}
