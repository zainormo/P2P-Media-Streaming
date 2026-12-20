using Xunit;
using Common.Contracts.Peers;
using Tracker.Modules.Peers;
using Tracker.Modules.Swarm;

namespace Tracker.Tests;

public class SwarmExpiryTests
{
    [Fact]
    public void SwarmAndPeerRegistryExpireEntriesUsingInjectedClock()
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var swarms = new SwarmService(TimeSpan.FromSeconds(90), () => now);
        var peers = new PeerRegistry(TimeSpan.FromSeconds(90), () => now);
        var announce = new AnnounceRequest("peer-a", "127.0.0.1:6881", "clip", 3, new[] { 0, 1, 2 });
        swarms.Announce(announce);
        peers.Upsert(new PeerInfo("peer-a", "127.0.0.1:6881"));
        Assert.Single(swarms.Peers("clip"));
        Assert.Single(peers.Active());

        now = now.AddSeconds(91);
        Assert.Empty(swarms.Peers("clip"));
        Assert.Empty(peers.Active());
        Assert.Equal(1, swarms.CleanupExpired());
        Assert.Equal(1, peers.CleanupExpired());
        Assert.Equal(0, swarms.SwarmCount);
    }
}
