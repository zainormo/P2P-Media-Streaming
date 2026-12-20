using Tracker.Modules.Peers;

namespace Tracker.Modules.Swarm;

public class SwarmCleanupService(
    SwarmService swarms,
    PeerRegistry peers,
    IConfiguration config,
    ILogger<SwarmCleanupService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var expirySeconds = Math.Max(1, config.GetValue("Swarm:ExpirySeconds", 90));
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));

        while (await timer.WaitForNextTickAsync(ct))
        {
            var removedSwarm = swarms.CleanupExpired();
            var removedPeers = peers.CleanupExpired();
            if (removedSwarm > 0 || removedPeers > 0)
            {
                log.LogInformation("Expired cleanup: removed {SwarmEntries} swarm entries and {Peers} peers (expiry={Expiry}s).",
                    removedSwarm, removedPeers, expirySeconds);
            }
        }
    }
}
