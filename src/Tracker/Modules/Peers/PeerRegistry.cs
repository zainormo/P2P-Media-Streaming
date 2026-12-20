using Common.Contracts.Peers;

namespace Tracker.Modules.Peers;

public class PeerRegistry
{
    readonly object sync = new();
    readonly Dictionary<string, (PeerInfo Info, DateTime Seen)> peers = new();
    readonly Func<DateTime> clock;

    public TimeSpan Expiry { get; }

    public PeerRegistry(IConfiguration config)
        : this(TimeSpan.FromSeconds(Math.Max(1, config.GetValue("Swarm:ExpirySeconds", 90))), () => DateTime.UtcNow)
    {
    }

    public PeerRegistry(TimeSpan expiry, Func<DateTime>? clock = null)
    {
        if (expiry <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(expiry), "Expiry must be positive.");

        Expiry = expiry;
        this.clock = clock ?? (() => DateTime.UtcNow);
    }

    public void Upsert(PeerInfo peer)
    {
        var now = clock();
        lock (sync)
            peers[peer.PeerId] = (peer, now);
    }

    public IEnumerable<PeerInfo> Active()
    {
        var cutoff = clock() - Expiry;
        lock (sync)
        {
            return peers.Values
                .Where(p => p.Seen > cutoff)
                .Select(p => p.Info)
                .ToList();
        }
    }

    public int CleanupExpired()
    {
        var cutoff = clock() - Expiry;
        lock (sync)
        {
            var expired = peers
                .Where(kv => kv.Value.Seen <= cutoff)
                .Select(kv => kv.Key)
                .ToList();

            foreach (var id in expired)
                peers.Remove(id);

            return expired.Count;
        }
    }
}
