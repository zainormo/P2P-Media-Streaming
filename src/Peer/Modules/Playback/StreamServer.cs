using System.Net;
using System.Text.Json;
using Common.Contracts.Media;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Peer.Modules.Chunks;
using Peer.Modules.Tracker;

namespace Peer.Modules.Playback;

public class StreamServer(
    ChunkStore store,
    ChunkDownloader downloader,
    TrackerClient tracker,
    IConfiguration config,
    ILogger<StreamServer> log) : BackgroundService
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{config["Peer:StreamPort"]}/");
        listener.Start();
        ct.Register(listener.Stop);

        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
            {
                break;
            }
            _ = HandleAsync(context, ct);
        }
    }

    async Task HandleAsync(HttpListenerContext context, CancellationToken ct)
    {
        var req = context.Request;
        var res = context.Response;
        AddCorsHeaders(res);

        try
        {
            if (req.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
            {
                res.StatusCode = 204;
                return;
            }

            var path = req.Url?.AbsolutePath.Trim('/') ?? "";
            if (path.StartsWith("status/", StringComparison.OrdinalIgnoreCase))
            {
                await HandleStatusAsync(path["status/".Length..], res, ct);
                return;
            }

            if (!Manifest.IsValidMediaId(path))
            {
                res.StatusCode = 400;
                return;
            }

            var manifest = await GetManifestAsync(path, ct);
            if (manifest is null)
            {
                res.StatusCode = 404;
                return;
            }

            var totalSize = manifest.Size;
            var rangeHeader = req.Headers["Range"];
            long start = 0;
            long end = totalSize - 1;
            var isPartial = false;

            if (!string.IsNullOrWhiteSpace(rangeHeader))
            {
                var status = ParseRange(rangeHeader, totalSize, out start, out end);
                if (status == RangeParseStatus.Unsatisfiable)
                {
                    res.StatusCode = 416;
                    res.Headers["Content-Range"] = $"bytes */{totalSize}";
                    return;
                }
                if (status == RangeParseStatus.Valid)
                    isPartial = true;
            }

            var chunkSize = manifest.ChunkSize;
            var firstChunk = (int)(start / chunkSize);
            var lastChunk = (int)(end / chunkSize);
            var waitTimeout = TimeSpan.FromSeconds(Math.Max(1, config.GetValue("Peer:ChunkWaitSeconds", 8)));

            // Prioritize the exact chunk the player requested (supports seeking & fast startup).
            downloader.SetPlaybackCursor(path, firstChunk);

            var firstReady = await WaitForChunkAsync(path, firstChunk, waitTimeout, ct);
            if (!firstReady)
            {
                res.StatusCode = 503;
                res.Headers["Retry-After"] = "1";
                return;
            }

            var contentLength = end - start + 1;
            res.StatusCode = isPartial ? 206 : 200;
            res.ContentType = ContentTypeFor(manifest.FileName);
            res.Headers["Accept-Ranges"] = "bytes";
            res.SendChunked = false;
            res.ContentLength64 = contentLength;
            if (isPartial)
                res.Headers["Content-Range"] = $"bytes {start}-{end}/{totalSize}";

            if (req.HttpMethod.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
                return;

            for (var chunkIndex = firstChunk; chunkIndex <= lastChunk; chunkIndex++)
            {
                if (ct.IsCancellationRequested) break;

                downloader.SetPlaybackCursor(path, chunkIndex);
                if (!await WaitForChunkAsync(path, chunkIndex, waitTimeout, ct))
                {
                    log.LogWarning("Timed out waiting for {MediaId} chunk {Chunk} during progressive stream.", path, chunkIndex);
                    break;
                }

                var data = await store.ReadAsync(path, chunkIndex, ct);
                if (data is null) break;

                var chunkStartByte = (long)chunkIndex * chunkSize;
                var sliceStart = (int)Math.Max(0, start - chunkStartByte);
                var sliceEnd = (int)Math.Min(data.Length - 1, end - chunkStartByte);
                var sliceLength = sliceEnd - sliceStart + 1;
                if (sliceLength <= 0) continue;

                await res.OutputStream.WriteAsync(data.AsMemory(sliceStart, sliceLength), ct);
                await res.OutputStream.FlushAsync(ct);
            }
        }
        catch (Exception e) when (e is HttpListenerException or IOException or OperationCanceledException)
        {
            log.LogDebug("Stream client disconnected: {Message}", e.Message);
        }
        finally
        {
            try { res.Close(); } catch { }
        }
    }

    async Task HandleStatusAsync(string mediaId, HttpListenerResponse res, CancellationToken ct)
    {
        if (!Manifest.IsValidMediaId(mediaId))
        {
            res.StatusCode = 400;
            return;
        }

        var manifest = await GetManifestAsync(mediaId, ct);
        if (manifest is null && store.Total(mediaId) == 0)
        {
            res.StatusCode = 404;
            return;
        }

        var status = downloader.GetStatus(mediaId);
        if (status.TotalChunks == 0 && manifest is not null)
            status = status with { TotalChunks = manifest.ChunkCount };

        var json = JsonSerializer.SerializeToUtf8Bytes(status, JsonOpts);
        res.StatusCode = 200;
        res.ContentType = "application/json";
        res.ContentLength64 = json.Length;
        await res.OutputStream.WriteAsync(json, ct);
    }

    async Task<Manifest?> GetManifestAsync(string mediaId, CancellationToken ct)
    {
        var local = await store.LoadManifestAsync(mediaId, ct);
        if (local is not null) return local;

        try
        {
            var remote = await tracker.GetManifestAsync(mediaId, ct);
            if (remote is not null && remote.IsValid(out _))
            {
                await store.SaveManifestAsync(remote, ct);
                store.SetTotal(mediaId, remote.ChunkCount);
            }
            return remote;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    async Task<bool> WaitForChunkAsync(string mediaId, int index, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!ct.IsCancellationRequested)
        {
            if (store.Has(mediaId, index)) return true;
            if (DateTime.UtcNow >= deadline) return false;
            await Task.Delay(100, ct);
        }
        return false;
    }

    enum RangeParseStatus { Ignore, Valid, Unsatisfiable }

    static RangeParseStatus ParseRange(string header, long totalSize, out long start, out long end)
    {
        start = 0;
        end = totalSize - 1;

        if (!header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase))
            return RangeParseStatus.Ignore;

        var spec = header["bytes=".Length..].Trim();
        if (spec.Contains(','))
            return RangeParseStatus.Ignore; // Multi-range not needed for video seeking.

        var parts = spec.Split('-', 2);
        if (parts.Length != 2)
            return RangeParseStatus.Unsatisfiable;

        if (parts[0].Length == 0 && parts[1].Length == 0)
            return RangeParseStatus.Unsatisfiable;

        if (parts[0].Length == 0)
        {
            if (!long.TryParse(parts[1], out var suffix) || suffix <= 0)
                return RangeParseStatus.Unsatisfiable;
            start = Math.Max(0, totalSize - suffix);
            end = totalSize - 1;
            return RangeParseStatus.Valid;
        }

        if (!long.TryParse(parts[0], out start) || start < 0 || start >= totalSize)
            return RangeParseStatus.Unsatisfiable;

        if (parts[1].Length == 0)
        {
            end = totalSize - 1;
            return RangeParseStatus.Valid;
        }

        if (!long.TryParse(parts[1], out end) || end < start)
            return RangeParseStatus.Unsatisfiable;

        end = Math.Min(end, totalSize - 1);
        return RangeParseStatus.Valid;
    }

    static string ContentTypeFor(string fileName) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".mp4" or ".m4v" => "video/mp4",
            ".webm" => "video/webm",
            _ => "application/octet-stream"
        };

    static void AddCorsHeaders(HttpListenerResponse res)
    {
        res.Headers["Access-Control-Allow-Origin"] = "*";
        res.Headers["Access-Control-Allow-Methods"] = "GET, HEAD, OPTIONS";
        res.Headers["Access-Control-Allow-Headers"] = "Range";
        res.Headers["Access-Control-Expose-Headers"] = "Content-Range, Content-Length, Accept-Ranges";
    }
}
