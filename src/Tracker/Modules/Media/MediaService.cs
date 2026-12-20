using System.Collections.Concurrent;
using System.Text.Json;
using Common.Contracts.Media;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tracker.Infrastructure.Database;

namespace Tracker.Modules.Media;

public class MediaService(AppDbContext db)
{
    public async Task<List<MediaItem>> AllAsync(string? q = null, string? genre = null, CancellationToken ct = default)
    {
        var items = await db.MediaItems.AsNoTracking().ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(q))
            items = items.Where(x => x.Title.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(genre))
            items = items.Where(x => x.Genres != null && x.Genres.Contains(genre, StringComparer.OrdinalIgnoreCase)).ToList();
        return items.OrderBy(x => x.Title).ToList();
    }

    public Task<MediaItem?> GetAsync(string id, CancellationToken ct = default) =>
        db.MediaItems.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<bool> SaveAsync(MediaItem item, CancellationToken ct = default)
    {
        var old = await db.MediaItems.FindAsync([item.Id], ct);
        if (old is null) db.MediaItems.Add(item);
        else
        {
            db.Entry(old).CurrentValues.SetValues(item);
        }
        await db.SaveChangesAsync(ct);
        return old is null;
    }
}

public enum ManifestSaveResult { Saved, Unchanged, Conflict }

public class ManifestService
{
    readonly ConcurrentDictionary<string, Manifest> manifests = new();

    public ManifestSaveResult Save(Manifest manifest)
    {
        if (manifests.TryAdd(manifest.MediaId, manifest)) return ManifestSaveResult.Saved;
        return manifests[manifest.MediaId].ContentEquals(manifest)
            ? ManifestSaveResult.Unchanged
            : ManifestSaveResult.Conflict;
    }

    public Manifest? Get(string mediaId) => manifests.GetValueOrDefault(mediaId);
}

public class MediaItemConfiguration : IEntityTypeConfiguration<MediaItem>
{
    public void Configure(EntityTypeBuilder<MediaItem> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Genres)
            .HasConversion(v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<string[]>(v, (JsonSerializerOptions?)null) ?? Array.Empty<string>());
        builder.Property(x => x.Genres).Metadata.SetValueComparer(new ValueComparer<string[]?>(
            (a, b) => a == b || (a != null && b != null && a.SequenceEqual(b)),
            value => value == null ? 0 : value.Aggregate(0, (hash, genre) => HashCode.Combine(hash, genre)),
            value => value == null ? null : value.ToArray()));
        builder.HasIndex(x => x.MovieLensItemId).IsUnique();
    }
}
