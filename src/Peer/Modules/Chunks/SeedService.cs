using System.Net;
using Common.Contracts.Media;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Peer.Modules.Tracker;

namespace Peer.Modules.Chunks;

public class SeedService(ChunkStore store, TrackerClient tracker, IConfiguration config, ILogger<SeedService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        foreach (var seed in config.GetSection("Peer:Seed").GetChildren())
        {
            var id = seed["Id"];
            var file = seed["File"];
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(file))
            {
                log.LogWarning("Skipping invalid Peer:Seed entry (missing Id or File).");
                continue;
            }

            var manifest = await store.ImportAsync(id, file, ct);
            log.LogInformation("Seeded {MediaId}: {Chunks} chunks ({Bytes} bytes, {ChunkSize} B/chunk), manifest saved.",
                manifest.MediaId, manifest.ChunkCount, manifest.Size, manifest.ChunkSize);

            await PublishWithRetryAsync(manifest, ct);
        }
    }

    async Task PublishWithRetryAsync(Manifest manifest, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= 10 && !ct.IsCancellationRequested; attempt++)
        {
            try
            {
                using var response = await tracker.PublishManifestAsync(manifest, ct);
                if (response.IsSuccessStatusCode)
                {
                    var body = await response.Content.ReadAsStringAsync(ct);
                    log.LogInformation("Published manifest for {MediaId} to tracker ({Status}): {Body}",
                        manifest.MediaId, (int)response.StatusCode, body);
                    return;
                }

                if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest)
                {
                    var body = await response.Content.ReadAsStringAsync(ct);
                    log.LogError("Tracker rejected manifest for {MediaId} ({Status}): {Body}",
                        manifest.MediaId, (int)response.StatusCode, body);
                    return;
                }

                log.LogWarning("Manifest publish for {MediaId} failed with {Status} (attempt {Attempt}/10).",
                    manifest.MediaId, (int)response.StatusCode, attempt);
            }
            catch (HttpRequestException e)
            {
                log.LogWarning("Tracker unreachable publishing manifest for {MediaId} (attempt {Attempt}/10): {Message}",
                    manifest.MediaId, attempt, e.Message);
            }

            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }
}
