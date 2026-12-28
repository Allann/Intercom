using System.Net;
using Intercom.ControlChannel;
using Intercom.Diagnostics;
using Intercom.Identity;
using Intercom.Chat;
using Intercom.AttentionCards;
using Intercom.Audio;
using Intercom.GroupVoice;

namespace Intercom.Pairing;

/// <summary>
/// Owns the real LAN pairing vertical slice: mutual-TLS listening/dialing,
/// certificate-to-discovered-peer routing, nonce exchange, SAS confirmation,
/// and persisted approval. The app shell only supplies a discovered endpoint
/// and reacts to pairing-state events.
/// </summary>
public sealed class LanPairingHost : IAsyncDisposable
{
    readonly IdentityStore _identityStore;
    readonly Func<SpkiPin, Guid?> _resolvePeerId;
    readonly IPeerTransportListener _listener;
    readonly IPeerTransportConnector _connector;
    readonly object _gate = new();
    readonly Dictionary<Guid, ActivePairing> _pairings = [];
    readonly Dictionary<Guid, TlsPairingTransport> _connections = [];
    readonly Dictionary<Guid, TaskCompletionSource> _connecting = [];
    readonly Dictionary<Guid, Capability> _peerCapabilities = [];
    readonly Capability _localCapabilities;
    readonly Func<DateTimeOffset> _clock;
    readonly PairingRateLimiter _rateLimiter = new(); // guarded by _gate
    Timer? _tickTimer;
    int _ticking;
    bool _disposed;

    static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    /// <summary>A pairing peer sends its first frame immediately, so a silent
    /// connection must not hold a socket open.</summary>
    static readonly TimeSpan FirstFrameTimeout = TimeSpan.FromSeconds(10);

    public event Action<Guid, string>? PairingCodeReady;
    public event Action<ApprovedPeer>? Approved;
    public event Action<Guid, Exception>? PairingFailed;

    /// <summary>Raised when a live ceremony ends without approval, for any
    /// reason. The displayed code is no longer valid. Raised after
    /// <see cref="PairingFailed"/> when both apply.</summary>
    public event Action<Guid>? PairingEnded;
    public event Action? ConnectionsChanged;
    public event Action<Guid, ControlFrame>? ApplicationFrameReceived;
    internal event Action<Guid, Guid>? DeliveryConfirmed;
    internal event Action<Guid>? ConnectionDropped;

    public IReadOnlyList<Guid> ConnectedPeerIds
    {
        get { lock (_gate) { return _connections.Keys.ToList(); } }
    }

    public IPAddress? ConnectedPeerAddress(Guid peerId)
    {
        lock (_gate) return _connections.TryGetValue(peerId, out var transport) ? transport.RemoteAddress : null;
    }

    public Capability PeerCapabilities(Guid peerId)
    {
        lock (_gate) return _peerCapabilities.GetValueOrDefault(peerId, Capability.Text);
    }

    public LanPairingHost(IdentityStore identityStore, int listenPort, Func<SpkiPin, Guid?> resolvePeerId,
        Capability localCapabilities = Capability.Text | Capability.ChatMarkdown | Capability.ChatImages | Capability.ChatTyping)
        : this(identityStore, resolvePeerId,
            new SslPeerTransportListener(identityStore.Identity.Certificate, listenPort),
            new SslPeerTransportConnector(identityStore.Identity.Certificate), localCapabilities)
    {
    }

    internal LanPairingHost(IdentityStore identityStore, Func<SpkiPin, Guid?> resolvePeerId,
        IPeerTransportListener listener, IPeerTransportConnector connector,
        Capability localCapabilities = Capability.Text | Capability.ChatMarkdown | Capability.ChatImages | Capability.ChatTyping,
        Func<DateTimeOffset>? clock = null)
    {
        _identityStore = identityStore;
        _resolvePeerId = resolvePeerId;
        _localCapabilities = localCapabilities;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _listener = listener;
        _connector = connector;
        _listener.ConnectionAccepted += OnConnectionAccepted;
    }

    public void Start()
    {
        _listener.Start();
        _tickTimer = new Timer(_ => OnTimerTick(), null, TickInterval, TickInterval);
        DiagnosticLog.Current.Info("pairing.listener-started", "Mutual-TLS pairing listener is active.");
    }

    void OnTimerTick()
    {
        if (Interlocked.Exchange(ref _ticking, 1) == 1) return;
        try { Tick(_clock()); }
        catch (Exception ex)
        {
            // An exception that escapes a timer callback ends the process.
            DiagnosticLog.Current.Error("pairing.tick-failed", "Pairing and connection maintenance failed.", ex);
        }
        finally { Volatile.Write(ref _ticking, 0); }
    }

    /// <summary>Expires old pairing requests (ADR-0002) and drops connections
    /// that have been silent for longer than the lease (ADR-0001). Presence
    /// frames arrive every 10 seconds, so a live connection is never silent
    /// for that long.</summary>
    internal void Tick(DateTimeOffset now)
    {
        List<PairingCeremonyCoordinator> ceremonies;
        List<KeyValuePair<Guid, TlsPairingTransport>> silent;
        lock (_gate)
        {
            ceremonies = _pairings.Values.Select(pairing => pairing.Ceremony).ToList();
            silent = _connections
                .Where(pair => now - pair.Value.LastReceivedAt > PeerConnectionStateMachine.LeaseTimeout)
                .ToList();
        }

        foreach (var ceremony in ceremonies) ceremony.Tick(now);
        _identityStore.PruneExpiredPairings(now);
        foreach (var (peerId, transport) in silent)
        {
            DiagnosticLog.Current.Warning("peer.lease-expired", $"peer={peerId}");
            OnConnectionDropped(peerId, transport);
        }
    }

    public async Task ConnectAsync(IPEndPoint endpoint, Guid remotePeerId, SpkiPin advertisedSpki, CancellationToken cancellationToken)
    {
        try
        {
            var connection = await _connector.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);
            var presentedSpki = SpkiHash.Compute(connection.RemoteCertificate);
            if (!SpkiPinConstantTimeComparer.Matches(presentedSpki, advertisedSpki))
            {
                await connection.DisposeAsync().ConfigureAwait(false);
                throw new InvalidOperationException("The peer certificate does not match its discovery advertisement.");
            }
            await BeginAsync(connection, remotePeerId, presentedSpki, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Current.Error("pairing.connect-failed", $"peer={remotePeerId} endpoint={endpoint}", ex);
            PairingFailed?.Invoke(remotePeerId, ex);
        }
    }

    /// <summary>Starts the ordinary pairing ceremony from a manually entered
    /// endpoint. Unlike LAN discovery, the endpoint supplies no identity
    /// claims: peer ID and SPKI are learned from the mutually-authenticated
    /// connection and then verified by the shared SAS ceremony.</summary>
    public async Task ConnectManualAsync(ManualPeerEndpoint endpoint, CancellationToken cancellationToken)
    {
        Guid remotePeerId = Guid.Empty;
        try
        {
            var resolved = await endpoint.ResolveAsync(cancellationToken).ConfigureAwait(false);
            var connection = await _connector.ConnectAsync(resolved, cancellationToken).ConfigureAwait(false);
            var remoteSpki = SpkiHash.Compute(connection.RemoteCertificate);
            var localNonce = PairingNonce.Generate();
            ControlFrame firstFrame;
            try
            {
                await connection.SendAsync(PairingCeremonyCoordinator.CreateCommitment(
                    _identityStore.Identity.SpkiSha256, _identityStore.Identity.PeerId, localNonce)
                    .ToFrame(Guid.NewGuid()), cancellationToken).ConfigureAwait(false);
                firstFrame = await ReceiveFirstFrameAsync(connection, cancellationToken).ConfigureAwait(false);
                remotePeerId = PairingFrameCodec.DecodeCommitment(firstFrame).PeerId;
            }
            catch
            {
                await connection.DisposeAsync().ConfigureAwait(false);
                throw;
            }
            await BeginAsync(connection, remotePeerId, remoteSpki, cancellationToken, firstFrame,
                localNonce, localCommitmentSent: true, manualEndpoint: endpoint).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Current.Error("pairing.manual-connect-failed", $"peer={remotePeerId} endpoint={endpoint}", ex);
            PairingFailed?.Invoke(remotePeerId, new InvalidOperationException($"Can’t reach this peer at the saved address ({endpoint}). {ex.Message}", ex));
        }
    }

    static async Task<ControlFrame> ReceiveFirstFrameAsync(IPeerTransportConnection connection, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(FirstFrameTimeout);
        ControlFrame? frame;
        try { frame = await connection.ReceiveAsync(timeout.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The other PC did not start pairing in time.");
        }

        if (frame is null)
            throw new InvalidOperationException("The other PC closed the connection before pairing began. Make sure that both PCs use the same Intercom version.");
        // Versions before the commitment step sent the nonce first. Accepting
        // that order would let an attacker switch the protection off.
        if (frame.Type != ControlMessageType.PairingCommitment)
            throw new InvalidOperationException("The other PC uses an older Intercom version. Update both PCs, then pair again.");
        return frame;
    }

    public async Task ConnectApprovedAsync(IPEndPoint endpoint, ApprovedPeer peer, CancellationToken cancellationToken)
    {
        if (peer.Revoked || peer.SpkiSha256 is not { } expectedSpki) return;
        var attempt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_disposed || _connections.ContainsKey(peer.PeerId) || !_connecting.TryAdd(peer.PeerId, attempt)) return;
        }

        try
        {
            var connection = await _connector.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);
            var presented = SpkiHash.Compute(connection.RemoteCertificate);
            if (!SpkiPinConstantTimeComparer.Matches(presented, expectedSpki))
            {
                await connection.DisposeAsync().ConfigureAwait(false);
                throw new InvalidOperationException("The approved peer presented a different identity certificate.");
            }
            if (_identityStore.FindApprovedBySpki(presented) is null)
            {
                // The user removed this device while the connection was opening.
                await connection.DisposeAsync().ConfigureAwait(false);
                return;
            }
            EstablishApprovedConnection(peer.PeerId, presented, connection, initiatedLocally: true);
            _identityStore.UpdateLastKnownEndpoint(peer.PeerId, endpoint.Address, endpoint.Port);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Current.Error("peer.reconnect-failed", $"peer={peer.PeerId} endpoint={endpoint}", ex);
        }
        finally
        {
            lock (_gate)
            {
                if (_connecting.TryGetValue(peer.PeerId, out var current) && ReferenceEquals(current, attempt))
                    _connecting.Remove(peer.PeerId);
            }
            attempt.SetResult();
        }
    }

    public async Task ConnectApprovedAsync(ManualPeerEndpoint endpoint, ApprovedPeer peer, CancellationToken cancellationToken)
    {
        try
        {
            var resolved = await endpoint.ResolveAsync(cancellationToken).ConfigureAwait(false);
            // A background attempt to the old address can be in progress. Wait
            // for it, or this address would never be tried.
            Task? inFlight;
            lock (_gate) { inFlight = _connecting.GetValueOrDefault(peer.PeerId)?.Task; }
            if (inFlight is not null) await inFlight.WaitAsync(cancellationToken).ConfigureAwait(false);
            await ConnectApprovedAsync(resolved, peer, cancellationToken).ConfigureAwait(false);
            if (ConnectedPeerIds.Contains(peer.PeerId))
                _identityStore.UpdateLastKnownEndpoint(peer.PeerId, endpoint.Host, endpoint.Port);
            else
                PairingFailed?.Invoke(peer.PeerId,
                    new InvalidOperationException($"Can’t reach this peer at the saved address ({endpoint}). The pairing is still approved; enter a new address and try again."));
        }
        catch (Exception ex)
        {
            DiagnosticLog.Current.Error("peer.manual-reconnect-failed", $"peer={peer.PeerId} endpoint={endpoint}", ex);
            PairingFailed?.Invoke(peer.PeerId, new InvalidOperationException($"Can’t reach this peer at the saved address ({endpoint}). {ex.Message}", ex));
        }
    }

    void OnConnectionAccepted(IPeerTransportConnection connection) => _ = AcceptAsync(connection);

    async Task AcceptAsync(IPeerTransportConnection connection)
    {
        SpkiPin? presented = null;
        try
        {
            var spki = SpkiHash.Compute(connection.RemoteCertificate);
            presented = spki;
            var approved = _identityStore.FindApprovedBySpki(spki);
            if (approved is not null && !approved.Revoked)
            {
                EstablishApprovedConnection(approved.PeerId, spki, connection, initiatedLocally: false);
                return;
            }

            var firstFrame = await ReceiveFirstFrameAsync(connection, CancellationToken.None).ConfigureAwait(false);
            var commitment = PairingFrameCodec.DecodeCommitment(firstFrame);
            var discoveredPeerId = _resolvePeerId(spki);
            if (discoveredPeerId is Guid expected && expected != commitment.PeerId)
                throw new InvalidOperationException("The peer ID in the pairing request does not match its discovery advertisement.");

            await BeginAsync(connection, commitment.PeerId, spki, CancellationToken.None, firstFrame).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Current.Error("pairing.inbound-failed", $"spki={presented}", ex);
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    async Task BeginAsync(IPeerTransportConnection connection, Guid remotePeerId, SpkiPin remoteSpki, CancellationToken cancellationToken, ControlFrame? firstFrame = null,
        PairingNonce? localNonce = null, bool localCommitmentSent = false, ManualPeerEndpoint? manualEndpoint = null)
    {
        var now = _clock();
        try { ReservePairing(connection.RemoteAddress, remotePeerId, now); }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        var transport = new TlsPairingTransport(connection, firstFrame);
        var ceremony = new PairingCeremonyCoordinator(
            transport,
            _identityStore,
            _identityStore.Identity.SpkiSha256,
            _identityStore.Identity.PeerId,
            remoteSpki,
            remotePeerId,
            connection.RemoteCertificate.RawData,
            now,
            localNonce: localNonce,
            localCommitmentSent: localCommitmentSent);

        bool added;
        lock (_gate) { added = !_disposed && _pairings.TryAdd(remotePeerId, new ActivePairing(ceremony, transport)); }
        if (!added)
        {
            await transport.DisposeAsync().ConfigureAwait(false);
            throw new InvalidOperationException("A live pairing connection already exists for this peer.");
        }

        ceremony.CodeReady += code =>
        {
            DiagnosticLog.Current.Info("pairing.code-ready", $"peer={remotePeerId}");
            PairingCodeReady?.Invoke(remotePeerId, code);
        };
        ceremony.Approved += peer =>
        {
            if (manualEndpoint is not null)
                _identityStore.UpdateLastKnownEndpoint(peer.PeerId, manualEndpoint.Host, manualEndpoint.Port);
            DiagnosticLog.Current.Info("pairing.approved", $"peer={peer.PeerId}");
            PromotePairingConnection(peer.PeerId, transport);
            Approved?.Invoke(peer);
        };
        ceremony.Rejected += () => EndPairing(remotePeerId, transport, ceremony.FailureReason);
        ceremony.Expired += () => EndPairing(remotePeerId, transport, "The pairing request expired. Try again.");
        transport.Dropped += () =>
        {
            ceremony.Cancel();
            EndPairing(remotePeerId, transport,
                "The other PC closed the connection before pairing was complete. Make sure that both PCs use the same Intercom version.");
        };

        try
        {
            transport.Start();
            await ceremony.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            ceremony.Cancel();
            EndPairing(remotePeerId, transport, failure: null);
            throw;
        }
    }

    /// <summary>Applies ADR-0002's limits: one request per peer, 5 attempts per
    /// source and 20 in total per 10 minutes. The source is the network
    /// address, because an attacker can make a new peer ID and certificate for
    /// every attempt.</summary>
    void ReservePairing(IPAddress remoteAddress, Guid remotePeerId, DateTimeOffset now)
    {
        if (!_identityStore.StartPairing(remotePeerId, now))
            throw new InvalidOperationException("A pairing request for this peer is already active.");

        var source = (remoteAddress.IsIPv4MappedToIPv6 ? remoteAddress.MapToIPv4() : remoteAddress).ToString();
        bool allowed;
        lock (_gate) { allowed = _rateLimiter.TryRecordAttempt(source, now); }
        if (allowed) return;

        _identityStore.CompletePairing(remotePeerId);
        throw new InvalidOperationException("There were too many pairing attempts. Wait 10 minutes, then try again.");
    }

    internal void PromotePairingConnection(Guid peerId, TlsPairingTransport transport)
    {
        var promoted = TryPromotePairingConnection(peerId, transport);
        CompletePromotion(peerId, transport, promoted);
    }

    bool TryPromotePairingConnection(Guid peerId, TlsPairingTransport transport)
    {
        lock (_gate)
        {
            _pairings.Remove(peerId);
            _connections.TryGetValue(peerId, out var existing);
            transport.MarkReceived(_clock());
            if (!PairingConnectionPromotion.ShouldPromote(existing, transport)) return false;
            _connections[peerId] = transport;
            return true;
        }
    }

    void CompletePromotion(Guid peerId, TlsPairingTransport transport, bool promoted)
    {
        if (PairingConnectionPromotion.ShouldDispose(promoted)) { _ = transport.DisposeAsync(); return; }
        WireApprovedTransport(peerId, transport, alreadyStarted: true);
        _ = transport.SendAsync(Hello.Current(_localCapabilities).ToFrame(Guid.NewGuid()), CancellationToken.None);
    }

    void EstablishApprovedConnection(Guid peerId, SpkiPin remoteSpki, IPeerTransportConnection connection, bool initiatedLocally)
    {
        var transport = new TlsPairingTransport(connection, null, initiatedLocally);
        transport.MarkReceived(_clock());
        TlsPairingTransport? existing;
        bool accepted;
        lock (_gate)
        {
            _connections.TryGetValue(peerId, out existing);
            accepted = !_disposed && (existing is null || DuplicateConnectionPolicy.ShouldReplace(
                _identityStore.Identity.SpkiSha256, remoteSpki, existing.InitiatedLocally, initiatedLocally));
            if (accepted)
            {
                _connections[peerId] = transport;
                _peerCapabilities.Remove(peerId);
            }
        }
        if (!accepted) { _ = transport.DisposeAsync(); return; }
        if (existing is not null)
        {
            DiagnosticLog.Current.Info("peer.connection-replaced", $"peer={peerId}");
            _ = existing.DisposeAsync();
            // Messages in progress on the old connection are lost (ADR-0001).
            ConnectionDropped?.Invoke(peerId);
        }
        WireApprovedTransport(peerId, transport, alreadyStarted: false);
        _ = transport.SendAsync(Hello.Current(_localCapabilities).ToFrame(Guid.NewGuid()), CancellationToken.None);
    }

    void WireApprovedTransport(Guid peerId, TlsPairingTransport transport, bool alreadyStarted)
    {
        transport.FrameReceived += frame => OnApprovedFrame(peerId, transport, frame);
        transport.Dropped += () => OnConnectionDropped(peerId, transport);
        if (!alreadyStarted) transport.Start();
        DiagnosticLog.Current.Info("peer.connected", $"peer={peerId}");
        ConnectionsChanged?.Invoke();
    }

    void OnApprovedFrame(Guid peerId, TlsPairingTransport transport, ControlFrame frame)
    {
        transport.MarkReceived(_clock());
        switch (frame.Type)
        {
            case ControlMessageType.Hello: ReceiveHello(peerId, frame); return;
            case ControlMessageType.Delivered: ReceiveDelivery(peerId, frame); return;
            case ControlMessageType.PairingCommitment:
            case ControlMessageType.PairingNonce:
            case ControlMessageType.PairingConfirm:
            case ControlMessageType.PairingReject: return;
            default: ReceiveApplicationFrame(peerId, transport, frame); return;
        }
    }

    void ReceiveHello(Guid peerId, ControlFrame frame)
    {
        try { StoreCapabilities(peerId, HelloFrameCodec.Decode(frame).Capabilities); }
        catch (MalformedFrameException) { }
        ConnectionsChanged?.Invoke();
    }

    void StoreCapabilities(Guid peerId, Capability capabilities)
    {
        lock (_gate) { _peerCapabilities[peerId] = capabilities; }
    }

    void ReceiveDelivery(Guid peerId, ControlFrame frame)
    {
        if (frame.CorrelationId is Guid deliveredFor) DeliveryConfirmed?.Invoke(peerId, deliveredFor);
    }

    void ReceiveApplicationFrame(Guid peerId, TlsPairingTransport transport, ControlFrame frame)
    {
        ApplicationFrameReceived?.Invoke(peerId, frame);
        _ = transport.SendAsync(new ControlFrame
        {
            Type = ControlMessageType.Delivered,
            MessageId = Guid.NewGuid(),
            CorrelationId = frame.MessageId,
            Payload = [],
        }, CancellationToken.None);
    }

    void OnConnectionDropped(Guid peerId, TlsPairingTransport transport)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(peerId, out var current) || !ReferenceEquals(current, transport)) return;
            _connections.Remove(peerId);
            _peerCapabilities.Remove(peerId);
        }
        _ = transport.DisposeAsync();
        DiagnosticLog.Current.Warning("peer.disconnected", $"peer={peerId}");
        ConnectionDropped?.Invoke(peerId);
        ConnectionsChanged?.Invoke();
    }

    public Task SendAsync(Guid peerId, ControlFrame frame, CancellationToken cancellationToken)
    {
        TlsPairingTransport transport;
        lock (_gate)
        {
            if (!_connections.TryGetValue(peerId, out transport!))
                throw new InvalidOperationException("That family member is offline.");
        }
        return transport.SendAsync(frame, cancellationToken);
    }

    /// <summary>Sends the same application frame to every currently connected
    /// approved peer. Each peer receives its own frame instance/message ID so
    /// Delivered receipts remain unambiguous per connection.</summary>
    public async Task BroadcastAsync(Func<ControlFrame> createFrame, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(createFrame);
        Guid[] peers;
        lock (_gate) { peers = _connections.Keys.ToArray(); }

        foreach (var peerId in peers)
        {
            try
            {
                await SendAsync(peerId, createFrame(), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // A peer can disconnect between the roster snapshot and send.
                // Presence is a lease and the next successful broadcast repairs it.
            }
        }
    }

    public IChatTransport CreateChatTransport(Guid peerId) => new LanPeerChatTransport(this, peerId);
    public IAttentionCardTransport CreateAttentionCardTransport(Guid peerId) => new LanPeerAttentionCardTransport(this, peerId);
    public IAudioControlTransport CreateAudioControlTransport(Guid peerId) => new LanPeerAudioControlTransport(this, peerId);
    public IGroupFloorTransport CreateGroupFloorTransport() => new LanGroupFloorTransport(this);

    public Task ConfirmAsync(Guid remotePeerId, string friendlyName, CancellationToken cancellationToken)
    {
        ActivePairing pairing;
        lock (_gate)
        {
            if (!_pairings.TryGetValue(remotePeerId, out pairing!))
                throw new InvalidOperationException("This pairing request is no longer active. Start pairing again.");
        }
        return pairing.Ceremony.ConfirmLocalAsync(friendlyName, cancellationToken);
    }

    public Task RejectAsync(Guid remotePeerId, CancellationToken cancellationToken)
    {
        ActivePairing pairing;
        lock (_gate)
        {
            if (!_pairings.TryGetValue(remotePeerId, out pairing!)) return Task.CompletedTask;
        }
        return pairing.Ceremony.RejectLocalAsync(cancellationToken);
    }

    public async Task<bool> ForgetAsync(Guid peerId)
    {
        TlsPairingTransport? connection;
        ActivePairing? pairing;
        lock (_gate)
        {
            _connections.Remove(peerId, out connection);
            _peerCapabilities.Remove(peerId);
            _pairings.Remove(peerId, out pairing);
            _connecting.Remove(peerId);
        }

        var forgotten = _identityStore.Forget(peerId);
        if (connection is not null) await connection.DisposeAsync().ConfigureAwait(false);
        if (pairing is not null && !ReferenceEquals(pairing.Transport, connection))
            await pairing.Transport.DisposeAsync().ConfigureAwait(false);
        if (forgotten)
        {
            ConnectionDropped?.Invoke(peerId);
            ConnectionsChanged?.Invoke();
        }
        return forgotten;
    }

    void EndPairing(Guid peerId, TlsPairingTransport transport, string? failure)
    {
        lock (_gate)
        {
            // An approved pairing already moved its transport to _connections.
            if (!_pairings.TryGetValue(peerId, out var pairing) || !ReferenceEquals(pairing.Transport, transport)) return;
            _pairings.Remove(peerId);
        }
        _ = transport.DisposeAsync();
        if (failure is not null) PairingFailed?.Invoke(peerId, new InvalidOperationException(failure));
        PairingEnded?.Invoke(peerId);
    }

    public async ValueTask DisposeAsync()
    {
        List<TlsPairingTransport> transports;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            transports = _pairings.Values.Select(value => value.Transport)
                .Concat(_connections.Values).Distinct().ToList();
            _pairings.Clear();
            _connections.Clear();
            _connecting.Clear();
        }
        _tickTimer?.Dispose();
        _listener.ConnectionAccepted -= OnConnectionAccepted;
        _listener.Dispose();
        foreach (var transport in transports) await transport.DisposeAsync().ConfigureAwait(false);
    }

    sealed record ActivePairing(PairingCeremonyCoordinator Ceremony, TlsPairingTransport Transport);

    internal sealed class TlsPairingTransport(IPeerTransportConnection connection, ControlFrame? firstFrame, bool initiatedLocally = false) : IPairingTransport, IAsyncDisposable
    {
        readonly CancellationTokenSource _cts = new();
        long _lastReceivedUtcTicks;
        int _disposed;
        public bool InitiatedLocally => initiatedLocally;
        public DateTimeOffset LastReceivedAt => new(Interlocked.Read(ref _lastReceivedUtcTicks), TimeSpan.Zero);
        public void MarkReceived(DateTimeOffset now) => Interlocked.Exchange(ref _lastReceivedUtcTicks, now.UtcTicks);
        public event Action<ControlFrame>? FrameReceived;
        public event Action? Dropped;
        public IPAddress RemoteAddress => connection.RemoteAddress;

        public void Start()
        {
            if (firstFrame is not null) FrameReceived?.Invoke(firstFrame);
            _ = ReceiveLoopAsync();
        }
        public Task SendAsync(ControlFrame frame, CancellationToken cancellationToken) => connection.SendAsync(frame, cancellationToken);

        async Task ReceiveLoopAsync()
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    var frame = await connection.ReceiveAsync(_cts.Token).ConfigureAwait(false);
                    if (frame is null) break;
                    FrameReceived?.Invoke(frame);
                }
            }
            catch (Exception) when (_cts.IsCancellationRequested) { } // This side closed the connection.
            catch (Exception ex)
            {
                DiagnosticLog.Current.Error("pairing.receive-failed", "TLS pairing receive loop failed.", ex);
            }
            if (!_cts.IsCancellationRequested) Dropped?.Invoke();
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
            _cts.Cancel();
            await connection.DisposeAsync().ConfigureAwait(false);
            _cts.Dispose();
        }
    }
}

sealed class LanPeerChatTransport : IChatTransport
{
    readonly LanPairingHost _host;
    readonly Guid _peerId;
    public event Action<ControlFrame>? FrameReceived;
    public event Action<Guid>? DeliveryConfirmed;
    public event Action? ConnectionDropped;
    public Capability RemoteCapabilities => _host.PeerCapabilities(_peerId);

    public LanPeerChatTransport(LanPairingHost host, Guid peerId)
    {
        _host = host; _peerId = peerId;
        host.ApplicationFrameReceived += OnFrame;
        host.DeliveryConfirmed += OnDelivered;
        host.ConnectionDropped += OnDropped;
    }
    void OnFrame(Guid peerId, ControlFrame frame)
    {
        LanPeerFrameRouter.ForwardChat(_peerId, peerId, frame, FrameReceived);
    }
    void OnDelivered(Guid peerId, Guid id) => LanPeerFrameRouter.ForwardPeerValue(_peerId, peerId, id, DeliveryConfirmed);
    void OnDropped(Guid peerId) => LanPeerFrameRouter.ForwardPeerSignal(_peerId, peerId, ConnectionDropped);
    public Task SendAsync(ControlFrame frame, CancellationToken cancellationToken) => _host.SendAsync(_peerId, frame, cancellationToken);
}

sealed class LanPeerAttentionCardTransport : IAttentionCardTransport
{
    readonly LanPairingHost _host;
    readonly Guid _peerId;
    public event Action<ControlFrame>? FrameReceived;
    public event Action<Guid>? DeliveryConfirmed;
    public event Action<Guid>? Acknowledged;
    public event Action<Guid>? Resolved;
    public event Action? ConnectionDropped;

    public LanPeerAttentionCardTransport(LanPairingHost host, Guid peerId)
    {
        _host = host; _peerId = peerId;
        host.ApplicationFrameReceived += OnFrame;
        host.DeliveryConfirmed += OnDelivered;
        host.ConnectionDropped += OnDropped;
    }
    void OnFrame(Guid peerId, ControlFrame frame)
    {
        LanPeerFrameRouter.ForwardAttentionCard(_peerId, peerId, frame, FrameReceived, Acknowledged, Resolved);
    }
    void OnDelivered(Guid peerId, Guid id) => LanPeerFrameRouter.ForwardPeerValue(_peerId, peerId, id, DeliveryConfirmed);
    void OnDropped(Guid peerId) => LanPeerFrameRouter.ForwardPeerSignal(_peerId, peerId, ConnectionDropped);
    public Task SendAsync(ControlFrame frame, CancellationToken cancellationToken) => _host.SendAsync(_peerId, frame, cancellationToken);
}

sealed class LanPeerAudioControlTransport : IAudioControlTransport
{
    readonly LanPairingHost _host;
    readonly Guid _peerId;
    public event Action<ControlFrame>? FrameReceived;
    public event Action? ConnectionDropped;

    public LanPeerAudioControlTransport(LanPairingHost host, Guid peerId)
    {
        _host = host;
        _peerId = peerId;
        host.ApplicationFrameReceived += OnFrame;
        host.ConnectionDropped += OnDropped;
    }

    void OnFrame(Guid peerId, ControlFrame frame)
    {
        LanPeerFrameRouter.ForwardAudio(_peerId, peerId, frame, FrameReceived);
    }

    void OnDropped(Guid peerId) => LanPeerFrameRouter.ForwardPeerSignal(_peerId, peerId, ConnectionDropped);
    public Task SendAsync(ControlFrame frame, CancellationToken cancellationToken) =>
        _host.SendAsync(_peerId, frame, cancellationToken);
}

internal enum AttentionCardFrameRoute { None, Card, Acknowledged, Resolved }

internal static class PairingConnectionPromotion
{
    internal static bool ShouldPromote(object? existing, object candidate) =>
        existing is null || ReferenceEquals(existing, candidate);

    internal static bool ShouldDispose(bool promoted) => !promoted;
}

internal static class LanPeerFrameRouter
{
    internal static void ForwardPeerValue<T>(Guid expectedPeerId, Guid peerId, T value, Action<T>? receive)
    { if (expectedPeerId == peerId) receive?.Invoke(value); }

    internal static void ForwardPeerSignal(Guid expectedPeerId, Guid peerId, Action? receive)
    { if (expectedPeerId == peerId) receive?.Invoke(); }

    internal static void ForwardChat(Guid expectedPeerId, Guid peerId, ControlFrame frame, Action<ControlFrame>? receive)
    { if (IsChatFrame(expectedPeerId, peerId, frame.Type)) receive?.Invoke(frame); }

    internal static void ForwardAudio(Guid expectedPeerId, Guid peerId, ControlFrame frame, Action<ControlFrame>? receive)
    { if (IsAudioFrame(expectedPeerId, peerId, frame.Type)) receive?.Invoke(frame); }

    internal static void ForwardGroupFloor(Guid peerId, ControlFrame frame, Action<Guid, ControlFrame>? receive)
    { if (frame.Type == ControlMessageType.GroupFloor) receive?.Invoke(peerId, frame); }

    internal static void ForwardAttentionCard(Guid expectedPeerId, Guid peerId, ControlFrame frame,
        Action<ControlFrame>? receive, Action<Guid>? acknowledge, Action<Guid>? resolve)
    {
        var route = AttentionCardRoute(expectedPeerId, peerId, frame);
        if (route == AttentionCardFrameRoute.Card) receive?.Invoke(frame);
        else if (route == AttentionCardFrameRoute.Acknowledged) acknowledge?.Invoke(frame.CorrelationId!.Value);
        else if (route == AttentionCardFrameRoute.Resolved) resolve?.Invoke(frame.CorrelationId!.Value);
    }

    internal static bool IsChatFrame(Guid expectedPeerId, Guid peerId, ControlMessageType type) =>
        expectedPeerId == peerId && type is ControlMessageType.Chat or ControlMessageType.ChatTyping
            or ControlMessageType.ChatImageStart or ControlMessageType.ChatImageChunk or ControlMessageType.ChatImageComplete
            or ControlMessageType.ChatImageReceived or ControlMessageType.ChatImageCancelled or ControlMessageType.ChatImageFailed;

    internal static bool IsAudioFrame(Guid expectedPeerId, Guid peerId, ControlMessageType type) =>
        expectedPeerId == peerId && type is ControlMessageType.AudioSessionOffer
            or ControlMessageType.AudioSessionAccepted or ControlMessageType.AudioSessionStopped
            or ControlMessageType.AudioSessionRejected;

    internal static AttentionCardFrameRoute AttentionCardRoute(Guid expectedPeerId, Guid peerId, ControlFrame frame)
    {
        if (expectedPeerId != peerId) return AttentionCardFrameRoute.None;
        return frame.Type switch
        {
            ControlMessageType.AttentionCard => AttentionCardFrameRoute.Card,
            ControlMessageType.Acknowledged when frame.CorrelationId.HasValue => AttentionCardFrameRoute.Acknowledged,
            ControlMessageType.Resolved when frame.CorrelationId.HasValue => AttentionCardFrameRoute.Resolved,
            _ => AttentionCardFrameRoute.None,
        };
    }
}

sealed class LanGroupFloorTransport : IGroupFloorTransport, IDisposable
{
    readonly LanPairingHost _host;

    public LanGroupFloorTransport(LanPairingHost host)
    {
        _host = host;
        _host.ApplicationFrameReceived += OnApplicationFrameReceived;
    }

    public event Action<Guid, ControlFrame>? FrameReceived;

    public async Task SendAsync(IEnumerable<Guid> participantPeerIds, ControlFrame frame, CancellationToken cancellationToken)
    {
        foreach (var peerId in participantPeerIds.Distinct())
            await _host.SendAsync(peerId, frame with { MessageId = Guid.NewGuid(), Payload = frame.Payload.ToArray() }, cancellationToken).ConfigureAwait(false);
    }

    void OnApplicationFrameReceived(Guid peerId, ControlFrame frame)
        => LanPeerFrameRouter.ForwardGroupFloor(peerId, frame, FrameReceived);

    public void Dispose() => _host.ApplicationFrameReceived -= OnApplicationFrameReceived;
}
