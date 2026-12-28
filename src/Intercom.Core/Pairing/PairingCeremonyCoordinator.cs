using Intercom.ControlChannel;
using Intercom.Diagnostics;
using Intercom.Identity;

namespace Intercom.Pairing;

/// <summary>
/// Orchestrates one pairing ceremony against one peer's live
/// <see cref="ConnectionTrust.PairingOnly"/> connection: generates this
/// side's nonce, exchanges <see cref="PairingCommitmentMessage"/> frames, only
/// then reveals the nonces in <see cref="PairingNonceMessage"/> frames, computes
/// the shared six-digit SAS once both nonces are known
/// (<see cref="PairingTranscript"/>), tracks confirmation state
/// (<see cref="PairingCeremony"/>), and — the instant both sides have
/// confirmed — pins the peer via <see cref="IdentityStore.Approve"/>.
///
/// One instance manages exactly one peer's ceremony, mirroring
/// <c>PeerControlChannel</c>'s "one instance, one peer" shape. This class
/// never races <c>PeerControlChannel.IdentityChanged</c>: that event only
/// ever fires for a connection with a specific expected approved peer (a
/// reconnect to someone already paired), while a pairing ceremony only ever
/// runs over a fresh <see cref="ConnectionTrust.PairingOnly"/> connection —
/// the two code paths are structurally disjoint, not coincidentally
/// non-overlapping.
///
/// Thread-safety: <see cref="OnFrameReceived"/> is expected to be invoked
/// from the control channel's receive-loop thread, while
/// <see cref="ConfirmLocalAsync"/>/<see cref="RejectLocalAsync"/>/
/// <see cref="Cancel"/>/<see cref="Tick"/> are expected to be invoked from
/// the UI thread. All ceremony-state mutation happens under a single gate,
/// never held across an await, mirroring <c>PeerControlChannel</c>'s own
/// discipline.
/// </summary>
public sealed class PairingCeremonyCoordinator
{
    readonly IPairingTransport _transport;
    readonly IdentityStore _identityStore;
    readonly SpkiPin _localSpki;
    readonly Guid _localPeerId;
    readonly SpkiPin _remoteSpki;
    readonly Guid _remotePeerIdHint;
    readonly byte[] _remoteCertificate;
    readonly PairingNonce _localNonce;
    readonly DateTimeOffset _startedAt;
    readonly Func<DateTimeOffset> _clock;

    readonly object _gate = new();
    readonly PairingCeremony _ceremony = new();
    PairingCommitmentMessage? _remoteCommitment;
    bool _localCommitmentSent;
    bool _localNonceRevealed;
    PairingPeerRecord? _remoteRecord;
    string? _code;
    string? _localFriendlyName;
    bool _finalized;

    /// <summary>Raised once both nonces are known and the six-digit code has
    /// been computed, formatted "NNN NNN" for display.</summary>
    public event Action<string>? CodeReady;

    /// <summary>Raised exactly once, the instant both sides have confirmed
    /// and the peer has been pinned via <see cref="IdentityStore.Approve"/>.</summary>
    public event Action<ApprovedPeer>? Approved;

    /// <summary>Raised on an explicit reject, local or remote. No trust-state
    /// change has occurred by the time this fires.</summary>
    public event Action? Rejected;

    /// <summary>Raised when the 2-minute window elapses before both sides
    /// confirmed. No trust-state change has occurred by the time this
    /// fires.</summary>
    public event Action? Expired;

    /// <summary>Set before <see cref="Rejected"/> is raised when this side
    /// stopped the ceremony because the remote side broke the protocol. Null
    /// for an ordinary human reject.</summary>
    public string? FailureReason { get; private set; }

    public PairingCeremonyPhase Phase { get { lock (_gate) { return _ceremony.Phase; } } }

    public PairingCeremonyCoordinator(
        IPairingTransport transport,
        IdentityStore identityStore,
        SpkiPin localSpki,
        Guid localPeerId,
        SpkiPin remoteSpki,
        Guid remotePeerIdHint,
        byte[] remoteCertificate,
        DateTimeOffset startedAt,
        Func<DateTimeOffset>? clock = null,
        PairingNonce? localNonce = null,
        bool localCommitmentSent = false)
    {
        _transport = transport;
        _identityStore = identityStore;
        _localSpki = localSpki;
        _localPeerId = localPeerId;
        _remoteSpki = remoteSpki;
        _remotePeerIdHint = remotePeerIdHint;
        _remoteCertificate = remoteCertificate;
        _startedAt = startedAt;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _localNonce = localNonce ?? PairingNonce.Generate();
        _localCommitmentSent = localCommitmentSent;

        _transport.FrameReceived += OnFrameReceived;
    }

    /// <summary>Sends this side's commitment, unless the caller already sent
    /// it. Call once, after construction. The nonce itself is revealed only
    /// after the remote commitment has arrived.</summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        bool alreadySent;
        lock (_gate) { alreadySent = _localCommitmentSent; }
        if (!alreadySent)
        {
            await _transport.SendAsync(
                CreateCommitment(_localSpki, _localPeerId, _localNonce).ToFrame(Guid.NewGuid()),
                cancellationToken).ConfigureAwait(false);
            lock (_gate) { _localCommitmentSent = true; }
        }
        await RevealNonceIfReadyAsync(cancellationToken).ConfigureAwait(false);
    }

    internal static PairingCommitmentMessage CreateCommitment(SpkiPin localSpki, Guid localPeerId, PairingNonce localNonce)
    {
        var reveal = CreateReveal(localPeerId, localNonce);
        return new PairingCommitmentMessage
        {
            Commitment = PairingCommitment.Compute(localSpki, reveal),
            PeerId = reveal.PeerId,
            ProtocolVersion = reveal.ProtocolVersion,
            Intent = reveal.Intent,
        };
    }

    static PairingNonceMessage CreateReveal(Guid localPeerId, PairingNonce localNonce) => new()
    {
        Nonce = localNonce,
        PeerId = localPeerId,
        ProtocolVersion = Hello.CurrentProtocolVersion,
        Intent = PairingIntent.Pair,
    };

    /// <summary>The order here is the security property: revealing this nonce
    /// before the remote side is committed would let a man in the middle search
    /// for a nonce that makes both displayed codes equal.</summary>
    async Task RevealNonceIfReadyAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_localNonceRevealed || !_localCommitmentSent || _remoteCommitment is null || _ceremony.IsTerminal) return;
            _localNonceRevealed = true;
        }
        await _transport.SendAsync(
            CreateReveal(_localPeerId, _localNonce).ToFrame(Guid.NewGuid()), cancellationToken).ConfigureAwait(false);
    }

    void OnFrameReceived(ControlFrame frame)
    {
        lock (_gate) { if (_ceremony.IsTerminal) return; }

        switch (frame.Type)
        {
            case ControlMessageType.PairingCommitment:
                HandleRemoteCommitment(PairingFrameCodec.DecodeCommitment(frame));
                break;
            case ControlMessageType.PairingNonce:
                HandleRemoteNonce(PairingFrameCodec.DecodeNonce(frame));
                break;
            case ControlMessageType.PairingConfirm:
                HandleConfirm(local: false);
                break;
            case ControlMessageType.PairingReject:
                HandleReject();
                break;
        }
    }

    void HandleRemoteCommitment(PairingCommitmentMessage message)
    {
        string? violation = null;
        lock (_gate)
        {
            if (_ceremony.IsTerminal) return;
            if (_remoteCommitment is not null) violation = "The other PC sent more than one pairing commitment.";
            else if (message.PeerId != _remotePeerIdHint) violation = "The other PC reported an unexpected peer ID.";
            else if (message.ProtocolVersion != Hello.CurrentProtocolVersion || message.Intent != PairingIntent.Pair)
                violation = "The other PC uses a different Intercom version. Update both PCs, then pair again.";
            else _remoteCommitment = message;
        }

        _ = violation is null ? RevealAfterCommitmentAsync() : FailAsync(violation);
    }

    async Task RevealAfterCommitmentAsync()
    {
        try
        {
            await RevealNonceIfReadyAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // The connection is dead. Its owner sees the drop and ends the ceremony.
            DiagnosticLog.Current.Warning("pairing.reveal-failed", $"peer={_remotePeerIdHint}", ex);
        }
    }

    void HandleRemoteNonce(PairingNonceMessage message)
    {
        string? code = null;
        lock (_gate)
        {
            if (_ceremony.IsTerminal || _remoteRecord is not null) return;

            if (_remoteCommitment is not null && PairingCommitment.Matches(_remoteCommitment, _remoteSpki, message))
            {
                _remoteRecord = new PairingPeerRecord
                {
                    Spki = _remoteSpki,
                    Nonce = message.Nonce,
                    PeerId = message.PeerId,
                };

                var localRecord = new PairingPeerRecord { Spki = _localSpki, Nonce = _localNonce, PeerId = _localPeerId };
                code = _code = PairingTranscript.ComputeCode(Hello.CurrentProtocolVersion, localRecord, _remoteRecord);
            }
        }

        if (code is null)
        {
            _ = FailAsync("The other PC failed the pairing security check. Pairing was stopped.");
            return;
        }
        CodeReady?.Invoke(FormatCode(code));
    }

    /// <summary>Stops the ceremony because the remote side broke the protocol.
    /// The phase becomes terminal before any I/O, so nothing can approve the
    /// peer while the reject frame is being sent.</summary>
    async Task FailAsync(string reason)
    {
        lock (_gate)
        {
            if (!_ceremony.Reject()) return;
            FailureReason = reason;
        }
        DiagnosticLog.Current.Warning("pairing.protocol-violation", $"peer={_remotePeerIdHint} reason={reason}");
        try
        {
            await _transport.SendAsync(PairingFrameCodec.RejectFrame(Guid.NewGuid()), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Current.Warning("pairing.reject-send-failed", $"peer={_remotePeerIdHint}", ex);
        }
        _identityStore.CompletePairing(_remotePeerIdHint);
        Rejected?.Invoke();
    }

    /// <summary>The local user stamped a postcard "approved". Sends the
    /// local Confirm frame immediately and finalizes approval if the remote
    /// side had already confirmed.</summary>
    public async Task ConfirmLocalAsync(string friendlyName, CancellationToken cancellationToken)
    {
        bool shouldSend;
        lock (_gate)
        {
            // No code means that the user had nothing to compare yet.
            shouldSend = _code is not null && !_ceremony.IsTerminal
                && _ceremony.Phase is not PairingCeremonyPhase.LocalConfirmed;
            if (shouldSend) _localFriendlyName = friendlyName;
        }
        if (!shouldSend) return;

        await _transport.SendAsync(PairingFrameCodec.ConfirmFrame(Guid.NewGuid()), cancellationToken).ConfigureAwait(false);
        HandleConfirm(local: true, friendlyName);
    }

    void HandleConfirm(bool local, string? friendlyName = null)
    {
        ApprovedPeer? newlyApproved = null;
        lock (_gate)
        {
            var changed = local ? _ceremony.ConfirmLocal() : _ceremony.ConfirmRemote();
            if (!changed) return;

            if (_ceremony.Phase == PairingCeremonyPhase.Approved && !_finalized)
            {
                _finalized = true;
                newlyApproved = FinalizeApproval(_localFriendlyName ?? friendlyName);
            }
        }

        if (newlyApproved is not null) Approved?.Invoke(newlyApproved);
    }

    ApprovedPeer FinalizeApproval(string? friendlyName)
    {
        var peer = new ApprovedPeer
        {
            PeerId = _remotePeerIdHint,
            FriendlyName = string.IsNullOrWhiteSpace(friendlyName) ? DefaultFriendlyName(_remotePeerIdHint) : friendlyName,
            SpkiSha256 = _remoteSpki,
            Certificate = _remoteCertificate,
            ApprovedAt = _clock(),
        };
        _identityStore.Approve(peer);
        _identityStore.CompletePairing(_remotePeerIdHint);
        return peer;
    }

    /// <summary>Sends an explicit, immediate reject (ADR-0002 — distinct
    /// from letting the window lapse).</summary>
    public async Task RejectLocalAsync(CancellationToken cancellationToken)
    {
        bool shouldSend;
        lock (_gate) { shouldSend = !_ceremony.IsTerminal; }
        if (!shouldSend) return;

        await _transport.SendAsync(PairingFrameCodec.RejectFrame(Guid.NewGuid()), cancellationToken).ConfigureAwait(false);
        HandleReject();
    }

    void HandleReject()
    {
        bool changed;
        lock (_gate) { changed = _ceremony.Reject(); }
        if (changed)
        {
            _identityStore.CompletePairing(_remotePeerIdHint);
            Rejected?.Invoke();
        }
    }

    /// <summary>Local-only cancellation (e.g. the user dismissed the
    /// postcard without stamping or tearing it). No frame is sent — this is
    /// deliberately distinct from <see cref="RejectLocalAsync"/>, which
    /// notifies the peer immediately. The remote side simply sees this
    /// ceremony expire after the normal 2-minute window if it doesn't
    /// separately reject.</summary>
    public void Cancel()
    {
        bool changed;
        lock (_gate) { changed = _ceremony.Cancel(); }
        if (changed) _identityStore.CompletePairing(_remotePeerIdHint);
    }

    /// <summary>Drive from a periodic timer (mirrors
    /// <c>PeerControlChannel.Tick</c>'s explicit-clock pattern). No-op unless
    /// the 2-minute window (<see cref="IdentityStore.PendingPairingExpiry"/>)
    /// has elapsed since the ceremony started.</summary>
    public void Tick(DateTimeOffset now)
    {
        if (now - _startedAt < IdentityStore.PendingPairingExpiry) return;

        bool changed;
        lock (_gate) { changed = _ceremony.Expire(); }
        if (changed)
        {
            _identityStore.CompletePairing(_remotePeerIdHint);
            Expired?.Invoke();
        }
    }

    static string FormatCode(string sixDigits) => $"{sixDigits[..3]} {sixDigits[3..]}";

    /// <summary>Used only when the caller supplies no friendly name at
    /// confirmation time — a short, stable placeholder derived from the
    /// peer's non-secret display ID, renameable later from the Rolodex.</summary>
    static string DefaultFriendlyName(Guid peerId) => $"New peer {peerId.ToString("N")[..8]}";
}
