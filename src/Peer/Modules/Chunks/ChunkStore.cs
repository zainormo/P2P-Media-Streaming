using System.Security.Cryptography;
using System.Text.Json;
using Common.Contracts.Media;
using Common.Protocol;
using Microsoft.Extensions.Configuration;

namespace Peer.Modules.Chunks;

public class ChunkStore(IConfiguration config)
{
    readonly string root = Path.GetFullPath(config["Peer:DataDir"] ?? "data");

    string Dir(string mediaId)
    {
        ValidateMediaId(mediaId);
        return Path.Combine(root, mediaId);
    }

    string ChunkPath(string mediaId, int index) => Path.Combine(Dir(mediaId), $"{index}.chunk");
    string ManifestPath(string mediaId) => Path.Combine(Dir(mediaId), "manifest.json");

    public static void ValidateMediaId(string mediaId)
    {
        if (!Manifest.IsValidMediaId(mediaId))
            throw new ArgumentException($"Invalid mediaId '{mediaId}'. Use 1-64 ASCII letters, digits, '-' or '_'.", nameof(mediaId));
    }

    public static string ComputeHash(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    public static bool VerifyHash(byte[] data, string expectedHash) =>
        Manifest.IsValidHash(expectedHash) &&
        string.Equals(ComputeHash(data), expectedHash, StringComparison.OrdinalIgnoreCase);

    public IEnumerable<string> MediaIds() =>
        Directory.Exists(root)
            ? Directory.GetDirectories(root).Select(Path.GetFileName).OfType<string>().Where(Manifest.IsValidMediaId)
            : Array.Empty<string>();

    public int Total(string mediaId)
    {
        if (!Manifest.IsValidMediaId(mediaId)) return 0;
        var file = Path.Combine(Dir(mediaId), "total");
        return File.Exists(file) && int.TryParse(File.ReadAllText(file), out var total) ? total : 0;
    }

    public void SetTotal(string mediaId, int total)
    {
        Directory.CreateDirectory(Dir(mediaId));
        File.WriteAllText(Path.Combine(Dir(mediaId), "total"), total.ToString());
    }

    public bool Has(string mediaId, int index) =>
        Manifest.IsValidMediaId(mediaId) && index >= 0 && File.Exists(ChunkPath(mediaId, index));

    public int[] Available(string mediaId)
    {
        if (!Manifest.IsValidMediaId(mediaId) || !Directory.Exists(Dir(mediaId)))
            return Array.Empty<int>();

        return Directory.GetFiles(Dir(mediaId), "*.chunk")
            .Select(f => int.TryParse(Path.GetFileNameWithoutExtension(f), out var i) ? i : -1)
            .Where(i => i >= 0)
            .Order()
            .ToArray();
    }

    public async Task<byte[]?> ReadAsync(string mediaId, int index, CancellationToken ct) =>
        Has(mediaId, index) ? await File.ReadAllBytesAsync(ChunkPath(mediaId, index), ct) : null;

    public async Task WriteAsync(string mediaId, int index, byte[] data, CancellationToken ct)
    {
        if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
        Directory.CreateDirectory(Dir(mediaId));
        await File.WriteAllBytesAsync(ChunkPath(mediaId, index), data, ct);
    }

    public async Task SaveManifestAsync(Manifest manifest, CancellationToken ct)
    {
        if (!manifest.IsValid(out var error))
            throw new ArgumentException($"Invalid manifest: {error}", nameof(manifest));

        Directory.CreateDirectory(Dir(manifest.MediaId));
        var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(ManifestPath(manifest.MediaId), json, ct);
    }

    public async Task<Manifest?> LoadManifestAsync(string mediaId, CancellationToken ct)
    {
        if (!Manifest.IsValidMediaId(mediaId)) return null;
        var path = ManifestPath(mediaId);
        if (!File.Exists(path)) return null;
        var json = await File.ReadAllTextAsync(path, ct);
        return JsonSerializer.Deserialize<Manifest>(json);
    }

    public async Task<Manifest> ImportAsync(string mediaId, string file, CancellationToken ct)
    {
        ValidateMediaId(mediaId);
        var fullPath = Path.GetFullPath(file);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Seed file not found: {fullPath}", fullPath);

        var hashes = new List<string>();
        long totalBytes = 0;
        await using var stream = File.OpenRead(fullPath);
        var buffer = new byte[Constants.ChunkSize];
        var index = 0;
        int read;

        while ((read = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, ct)) > 0)
        {
            var chunk = buffer[..read];
            await WriteAsync(mediaId, index++, chunk, ct);
            hashes.Add(ComputeHash(chunk));
            totalBytes += read;
        }

        if (totalBytes == 0)
            throw new InvalidOperationException($"Seed file is empty: {fullPath}");

        SetTotal(mediaId, index);
        var manifest = new Manifest(
            mediaId,
            Path.GetFileName(fullPath),
            totalBytes,
            Constants.ChunkSize,
            index,
            hashes.ToArray());

        await SaveManifestAsync(manifest, ct);
        return manifest;
    }
}
