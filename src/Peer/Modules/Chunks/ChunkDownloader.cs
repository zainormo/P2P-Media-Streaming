using System.Net.Sockets;
using Common.Protocol;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Peer.Modules.Tracker;
using Peer.Modules.Transport;

namespace Peer.Modules.Chunks;

public class ChunkDownloader(TrackerClient tracker, ChunkStore store, IConfiguration config, ILogger<ChunkDownloader> log) : BackgroundService
{
    int hashMismatches;

    public int HashMismatches => Volatile.Read(ref hashMismatches);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var ids = config.GetSection("Peer:Download").Get<string[]>() ?? Array.Empty<string>();
        foreach (var id in ids) await DownloadAsync(id, ct);
    }

    async Task DownloadAsync(string mediaId, CancellationToken ct)
    {
        var self = config["Peer:Id"];
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var manifest = await tracker.GetManifestAsync(mediaId, ct);
                if (manifest is null)
                {
                    log.LogInformation("Waiting for manifest for {MediaId}...", mediaId);
                    await Task.Delay(TimeSpan.FromSeconds(2), ct);
                    continue;
                }

                if (manifest.ChunkSize != Constants.ChunkSize)
                {
                    log.LogError("Chunk size mismatch for {MediaId}: manifest={ManifestSize}, peer={PeerSize}. Aborting.",
                        mediaId, manifest.ChunkSize, Constants.ChunkSize);
                    return;
                }

                await store.SaveManifestAsync(manifest, ct);
                store.SetTotal(mediaId, manifest.ChunkCount);

                var missing = Enumerable.Range(0, manifest.ChunkCount).Where(i => !store.Has(mediaId, i)).ToList();
                if (missing.Count == 0)
                {
                    log.LogInformation("Completed verified download of {MediaId} ({Chunks} chunks, {Mismatches} hash mismatches).",
                        mediaId, manifest.ChunkCount, HashMismatches);
                    return;
                }

                var swarm = (await tracker.SwarmAsync(mediaId, ct)).Where(p => p.PeerId != self).ToList();
                foreach (var index in missing)
                {
                    var expectedHash = manifest.ChunkHashes[index];
                    foreach (var peer in swarm.Where(p => p.Chunks.Contains(index)))
                    {
                        var result = await TryFetchAsync(peer.Address, mediaId, index, ct);
                        if (result.Status == ChunkFetchStatus.NotFound)
                        {
                            log.LogInformation("Peer {Peer} ({Address}) reported NotFound for {MediaId} chunk {Index}. Trying next peer.",
                                peer.PeerId, peer.Address, mediaId, index);
                            continue;
                        }

                        if (result.Status != ChunkFetchStatus.Found || result.Data is null)
                            continue;

                        if (!ChunkStore.VerifyHash(result.Data, expectedHash))
                        {
                            var count = Interlocked.Increment(ref hashMismatches);
                            log.LogWarning("SHA-256 mismatch for {MediaId} chunk {Index} from {Peer} ({Address}) — discarded (total mismatches: {Count}). Trying another peer.",
                                mediaId, index, peer.PeerId, peer.Address, count);
                            continue;
                        }

                        await store.WriteAsync(mediaId, index, result.Data, ct);
                        log.LogInformation("Verified chunk {Index}/{Last} for {MediaId} from {Peer}.",
                            index, manifest.ChunkCount - 1, mediaId, peer.PeerId);
                        break;
                    }
                }
            }
            catch (HttpRequestException e)
            {
                log.LogWarning("Tracker unreachable: {Message}", e.Message);
            }

            await Task.Delay(TimeSpan.FromSeconds(5), ct);
        }
    }

    static async Task<ChunkFetchResult> TryFetchAsync(string address, string mediaId, int index, CancellationToken ct)
    {
        try
        {
            return await PeerConnection.FetchChunkAsync(address, mediaId, index, ct);
        }
        catch (Exception e) when (e is IOException or SocketException or EndOfStreamException)
        {
            return new ChunkFetchResult(ChunkFetchStatus.Failed);
        }
    }
}
