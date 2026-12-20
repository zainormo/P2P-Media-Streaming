using Common.Contracts.Peers;

namespace Tracker.Modules.Swarm;

public class SwarmService
{
    readonly object sync = new();
    readonly Dictionary<string, Dictionary<string, (AnnounceRequest Request, DateTime LastSeen)>> swarms = new();
    readonly Func<DateTime> clock;

    public TimeSpan Expiry { get; }

    public SwarmService(IConfiguration config)
        : this(TimeSpan.FromSeconds(Math.Max(1, config.GetValue("Swarm:ExpirySeconds", 90))), () => DateTime.UtcNow)
    {
    }

    public SwarmService(TimeSpan expiry, Func<DateTime>? clock = null)
    {
        if (expiry <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(expiry), "Expiry must be positive.");

        Expiry = expiry;
        this.clock = clock ?? (() => DateTime.UtcNow);
    }

    public int SwarmCount
    {
        get
        {
            lock (sync) return swarms.Count;
        }
    }

    public void Announce(AnnounceRequest request)
    {
        var now = clock();
        lock (sync)
        {
            if (!swarms.TryGetValue(request.MediaId, out var swarm))
            {
                swarm = new Dictionary<string, (AnnounceRequest, DateTime)>();
                swarms[request.MediaId] = swarm;
            }
            swarm[request.PeerId] = (request, now);
        }
    }

    public IEnumerable<AnnounceRequest> Peers(string mediaId)
    {
        var cutoff = clock() - Expiry;
        lock (sync)
        {
            if (!swarms.TryGetValue(mediaId, out var swarm))
                return Array.Empty<AnnounceRequest>();

            return swarm.Values
                .Where(entry => entry.LastSeen > cutoff)
                .Select(entry => entry.Request)
                .ToList();
        }
    }

    public int CleanupExpired()
    {
        var cutoff = clock() - Expiry;
        var removed = 0;

        lock (sync)
        {
            var emptySwarms = new List<string>();
            foreach (var (mediaId, swarm) in swarms)
            {
                var expiredPeers = swarm
                    .Where(kv => kv.Value.LastSeen <= cutoff)
                    .Select(kv => kv.Key)
                    .ToList();

                foreach (var peerId in expiredPeers)
                {
                    swarm.Remove(peerId);
                    removed++;
                }

                if (swarm.Count == 0)
                    emptySwarms.Add(mediaId);
            }

            foreach (var mediaId in emptySwarms)
                swarms.Remove(mediaId);
        }

        return removed;
    }
}
