using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;
using Common.Contracts.Peers;
using Common.DataStructures;
using Common.Protocol;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Peer.Modules.Tracker;
using Peer.Modules.Transport;

namespace Peer.Modules.Chunks;

public record DownloadStatus(
    string MediaId,
    int DownloadedChunks,
    int TotalChunks,
    int ActivePeers,
    int HashMismatches,
    int FalsePositives);

public class ChunkDownloader(TrackerClient tracker, ChunkStore store, IConfiguration config, ILogger<ChunkDownloader> log) : BackgroundService
{
    readonly ConcurrentDictionary<string, int> playbackCursors = new();
    readonly ConcurrentDictionary<string, int> activePeers = new();
    readonly ConcurrentDictionary<string, DateTime> deadPeersUntil = new();
    readonly SemaphoreSlim wakeSignal = new(0, 1);

    int hashMismatches;
    int falsePositives;

    public int HashMismatches => Volatile.Read(ref hashMismatches);
    public int FalsePositives => Volatile.Read(ref falsePositives);

    public void SetPlaybackCursor(string mediaId, int chunkIndex)
    {
        var clamped = Math.Max(0, chunkIndex);
        var previous = playbackCursors.GetOrAdd(mediaId, 0);
        playbackCursors[mediaId] = clamped;

        if (clamped != previous)
        {
            log.LogInformation("Prioritizing playback window for {MediaId} at chunk {Chunk}.", mediaId, clamped);
            if (wakeSignal.CurrentCount == 0)
            {
                try { wakeSignal.Release(); }
                catch (SemaphoreFullException) { }
            }
        }
    }

    public DownloadStatus GetStatus(string mediaId) =>
        new(
            mediaId,
            store.Available(mediaId).Length,
            store.Total(mediaId),
            activePeers.GetValueOrDefault(mediaId, 0),
            HashMismatches,
            FalsePositives);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var ids = config.GetSection("Peer:Download").Get<string[]>() ?? Array.Empty<string>();
        foreach (var id in ids) await DownloadAsync(id, ct);
    }

    async Task DownloadAsync(string mediaId, CancellationToken ct)
    {
        var self = config["Peer:Id"];
        var windowSize = Math.Max(1, config.GetValue("Peer:PlaybackWindowChunks", 3));
        ChunkScheduler? scheduler = null;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var manifest = await tracker.GetManifestAsync(mediaId, ct);
                if (manifest is null)
                {
                    log.LogInformation("Waiting for manifest for {MediaId}...", mediaId);
                    await WaitAsync(TimeSpan.FromSeconds(2), ct);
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

                if (scheduler is null || scheduler.TotalChunks != manifest.ChunkCount)
                {
                    scheduler = new ChunkScheduler(manifest.ChunkCount);
                    for (var i = 0; i < manifest.ChunkCount; i++)
                    {
                        if (store.Has(mediaId, i))
                            scheduler.MarkCompleted(i);
                    }
                }

                var remaining = Enumerable.Range(0, manifest.ChunkCount).Count(i => !store.Has(mediaId, i));
                if (remaining == 0)
                {
                    activePeers[mediaId] = 0;
                    log.LogInformation("Completed verified download of {MediaId} ({Chunks} chunks, {Mismatches} hash mismatches, {FalsePositives} Bloom false positives).",
                        mediaId, manifest.ChunkCount, HashMismatches, FalsePositives);
                    return;
                }

                var swarm = (await tracker.SwarmAsync(mediaId, ct))
                    .Where(p => p.PeerId != self)
                    .Select(p => new PeerView(p, TryBuildFilter(p)))
                    .ToList();
                activePeers[mediaId] = swarm.Count;

                var rarityCounts = new int[manifest.ChunkCount];
                for (var i = 0; i < manifest.ChunkCount; i++)
                {
                    if (scheduler.IsCompleted(i)) continue;
                    foreach (var peer in swarm)
                    {
                        if (peer.MightHave(i))
                            rarityCounts[i]++;
                    }
                }
                scheduler.UpdateAvailability(rarityCounts);

                var attemptedThisRound = new HashSet<int>();
                while (!ct.IsCancellationRequested)
                {
                    var cursor = playbackCursors.GetValueOrDefault(mediaId, 0);
                    if (!scheduler.TryPickNext(cursor, windowSize, attemptedThisRound, out var index, out var rarity, out var reason))
                        break;

                    var candidates = swarm.Where(p => p.MightHave(index) &&
                        (!deadPeersUntil.TryGetValue(p.Info.PeerId, out var until) || until <= DateTime.UtcNow)).ToList();
                    var expectedHash = manifest.ChunkHashes[index];
                    var downloaded = false;
                    string? failedPeer = null;
                    long failureStarted = 0;

                    foreach (var peer in candidates)
                    {
                        log.LogInformation("Selected chunk {Index}/{Last} for {MediaId} via {Reason} (rarity={Rarity}) from {Peer} ({Address}).",
                            index, manifest.ChunkCount - 1, mediaId, reason, rarity, peer.Info.PeerId, peer.Info.Address);

                        var result = await TryFetchAsync(peer.Info.Address, mediaId, index, ct);
                        if (result.Status == ChunkFetchStatus.Failed)
                        {
                            deadPeersUntil[peer.Info.PeerId] = DateTime.UtcNow.AddSeconds(10);
                            failedPeer ??= peer.Info.PeerId;
                            failureStarted = failureStarted == 0 ? Stopwatch.GetTimestamp() : failureStarted;
                            continue;
                        }
                        if (result.Status == ChunkFetchStatus.NotFound)
                        {
                            if (peer.Filter is not null)
                            {
                                var fp = Interlocked.Increment(ref falsePositives);
                                log.LogInformation("Bloom filter false positive: {Peer} returned NotFound for {MediaId} chunk {Index} (total false positives: {Count}). Trying next peer.",
                                    peer.Info.PeerId, mediaId, index, fp);
                            }
                            else
                            {
                                log.LogInformation("Peer {Peer} returned NotFound for {MediaId} chunk {Index}. Trying next peer.",
                                    peer.Info.PeerId, mediaId, index);
                            }
                            continue;
                        }

                        if (result.Status != ChunkFetchStatus.Found || result.Data is null)
                            continue;

                        if (!ChunkStore.VerifyHash(result.Data, expectedHash))
                        {
                            var count = Interlocked.Increment(ref hashMismatches);
                            log.LogWarning("SHA-256 mismatch for {MediaId} chunk {Index} from {Peer} ({Address}) — discarded (total mismatches: {Count}). Trying another peer.",
                                mediaId, index, peer.Info.PeerId, peer.Info.Address, count);
                            continue;
                        }

                        await store.WriteAsync(mediaId, index, result.Data, ct);
                        scheduler.MarkCompleted(index);
                        if (failedPeer is not null && failureStarted != 0)
                        {
                            var elapsedMs = (long)Stopwatch.GetElapsedTime(failureStarted).TotalMilliseconds;
                            log.LogWarning("Rerouted {MediaId} chunk {Index} from {FailedPeer} to {NextPeer} in {ElapsedMs} ms",
                                mediaId, index, failedPeer, peer.Info.PeerId, elapsedMs);
                        }
                        log.LogInformation("Verified chunk {Index}/{Last} for {MediaId} from {Peer} ({Reason}, rarity={Rarity}).",
                            index, manifest.ChunkCount - 1, mediaId, peer.Info.PeerId, reason, rarity);
                        downloaded = true;
                        break;
                    }

                    if (!downloaded)
                    {
                        attemptedThisRound.Add(index);
                        scheduler.Requeue(index);
                    }
                }
            }
            catch (HttpRequestException e)
            {
                log.LogWarning("Tracker unreachable: {Message}", e.Message);
            }

            await WaitAsync(TimeSpan.FromSeconds(2), ct);
        }
    }

    async Task WaitAsync(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await wakeSignal.WaitAsync(delay, ct);
        }
        catch (OperationCanceledException)
        {
        }
    }

    static BloomFilter? TryBuildFilter(AnnounceRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.BloomFilterBits) || request.BloomFilterHashCount < 1)
            return null;

        try
        {
            return BloomFilter.FromBase64(request.BloomFilterBits, request.BloomFilterHashCount);
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            return null;
        }
    }

    async Task<ChunkFetchResult> TryFetchAsync(string address, string mediaId, int index, CancellationToken ct)
    {
        try
        {
            var connectMs = Math.Max(1, config.GetValue("Peer:ConnectTimeoutMs", 1500));
            var readMs = Math.Max(1, config.GetValue("Peer:ReadTimeoutMs", 1500));
            return await PeerConnection.FetchChunkAsync(address, mediaId, index,
                TimeSpan.FromMilliseconds(connectMs), TimeSpan.FromMilliseconds(readMs), ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is IOException or SocketException or EndOfStreamException or OperationCanceledException)
        {
            return new ChunkFetchResult(ChunkFetchStatus.Failed);
        }
    }

    sealed record PeerView(AnnounceRequest Info, BloomFilter? Filter)
    {
        public bool MightHave(int chunkIndex) =>
            Filter is not null ? Filter.MightContain(chunkIndex) : Info.Chunks.Contains(chunkIndex);
    }
}
