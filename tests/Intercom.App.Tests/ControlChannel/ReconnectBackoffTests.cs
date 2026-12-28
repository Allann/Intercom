using Intercom.ControlChannel;
using Intercom.Identity;
using Xunit;

namespace Intercom.App.Tests.ControlChannel;

public class ReconnectBackoffTests
{
    static readonly DateTimeOffset Epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    readonly ReconnectBackoff _backoff = new();
    readonly Guid _peer = Guid.NewGuid();

    [Fact]
    public void Delay_DoublesUpToTheMaximum()
    {
        var attempts = new List<double>();
        for (var second = 0; second <= 1300; second++)
            if (_backoff.TryTakeAttempt(_peer, Epoch.AddSeconds(second))) attempts.Add(second);

        Assert.Equal([5, 15, 35, 75, 155, 315, 615, 915, 1215], attempts);
    }

    [Fact]
    public void TakeDue_ReturnsOnlyDisconnectedPeersWithASavedAddress()
    {
        var offline = Peer("10.0.0.2", 47811);
        var online = Peer("10.0.0.3", 47811);
        var revoked = Peer("10.0.0.4", 47811);
        revoked.Revoked = true;
        ApprovedPeer[] peers = [offline, online, revoked, Peer(null, 47811), Peer("10.0.0.5", null), Peer("10.0.0.6", 0)];

        Assert.Empty(_backoff.TakeDue(peers, [online.PeerId], Epoch));
        Assert.Equal([offline], _backoff.TakeDue(peers, [online.PeerId], Epoch.AddSeconds(5)));

        // A drop after a connection starts again from the initial delay.
        Assert.Empty(_backoff.TakeDue(peers, [], Epoch.AddSeconds(6)));
        Assert.Equal([online], _backoff.TakeDue(peers, [], Epoch.AddSeconds(11)));
    }

    static ApprovedPeer Peer(string? address, int? port) => new()
    {
        PeerId = Guid.NewGuid(),
        FriendlyName = "Peer",
        SpkiSha256 = new SpkiPin(new byte[32]),
        Certificate = [1],
        ApprovedAt = Epoch,
        LastKnownAddress = address,
        LastKnownPort = port,
    };

    [Fact]
    public void Reset_StartsAgainFromTheInitialDelay()
    {
        _backoff.TryTakeAttempt(_peer, Epoch);
        Assert.True(_backoff.TryTakeAttempt(_peer, Epoch.AddSeconds(5)));

        _backoff.Reset(_peer);

        Assert.False(_backoff.TryTakeAttempt(_peer, Epoch.AddSeconds(100)));
        Assert.True(_backoff.TryTakeAttempt(_peer, Epoch.AddSeconds(105)));
    }
}
