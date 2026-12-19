using System.Collections.Concurrent;
using Common.Contracts.Media;

namespace Tracker.Modules.Media;

public enum ManifestSaveResult
{
    Saved,
    Unchanged,
    Conflict
}

public class MediaService
{
    readonly ConcurrentDictionary<string, MediaItem> items = new();
    readonly ConcurrentDictionary<string, Manifest> manifests = new();

    public IEnumerable<MediaItem> All() => items.Values;

    public void Add(MediaItem item) => items[item.Id] = item;

    public ManifestSaveResult SaveManifest(Manifest manifest)
    {
        if (manifests.TryAdd(manifest.MediaId, manifest))
            return ManifestSaveResult.Saved;

        var existing = manifests[manifest.MediaId];
        return existing.ContentEquals(manifest)
            ? ManifestSaveResult.Unchanged
            : ManifestSaveResult.Conflict;
    }

    public Manifest? GetManifest(string mediaId) =>
        manifests.TryGetValue(mediaId, out var manifest) ? manifest : null;
}
