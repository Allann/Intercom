using Intercom.Identity;

namespace Intercom.ControlChannel;

/// <summary>
/// Decides when a disconnected peer may be dialed again. The delay doubles
/// after each attempt, so a PC that is off for hours causes little traffic and
/// few log entries.
/// </summary>
public sealed class ReconnectBackoff
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan MaximumDelay = TimeSpan.FromMinutes(5);

    readonly object _gate = new();
    readonly Dictionary<Guid, (DateTimeOffset DueAt, TimeSpan Delay)> _peers = [];

    /// <summary>Peers whose saved address can be dialed.</summary>
    public static IReadOnlyList<ApprovedPeer> WithSavedAddress(IEnumerable<ApprovedPeer> peers) => peers.Where(peer =>
        !peer.Revoked && peer.SpkiSha256 is not null &&
        peer.LastKnownPort is > 0 and <= 65535 &&
        !string.IsNullOrWhiteSpace(peer.LastKnownAddress)).ToList();

    /// <summary>Returns the peers to dial now, and resets the connected ones.</summary>
    public IReadOnlyList<ApprovedPeer> TakeDue(
        IEnumerable<ApprovedPeer> peers, IReadOnlyCollection<Guid> connectedPeerIds, DateTimeOffset now)
    {
        var due = new List<ApprovedPeer>();
        foreach (var peer in WithSavedAddress(peers))
        {
            if (connectedPeerIds.Contains(peer.PeerId)) Reset(peer.PeerId);
            else if (TryTakeAttempt(peer.PeerId, now)) due.Add(peer);
        }
        return due;
    }

    /// <summary>True if an attempt is due now. A true result also schedules
    /// the next attempt. The first call for a peer only starts its delay.</summary>
    public bool TryTakeAttempt(Guid peerId, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (!_peers.TryGetValue(peerId, out var entry))
            {
                _peers[peerId] = (now + InitialDelay, InitialDelay);
                return false;
            }
            if (now < entry.DueAt) return false;

            var next = entry.Delay * 2 < MaximumDelay ? entry.Delay * 2 : MaximumDelay;
            _peers[peerId] = (now + next, next);
            return true;
        }
    }

    /// <summary>Call while the peer is connected, so that the next drop starts
    /// again from <see cref="InitialDelay"/>.</summary>
    public void Reset(Guid peerId)
    {
        lock (_gate) { _peers.Remove(peerId); }
    }
}
