using System.Text.Json;
using Common.Contracts.Media;
using Microsoft.EntityFrameworkCore;
using Tracker.Infrastructure.Database;

namespace Tracker.Modules.Media;

public static class CatalogSeedLoader
{
    public static async Task SeedIfEmptyAsync(AppDbContext db, string file, CancellationToken ct = default)
    {
        if (await db.MediaItems.AnyAsync(ct)) return;
        if (!File.Exists(file)) throw new FileNotFoundException("Catalog seed file is missing.", file);
        var json = await File.ReadAllTextAsync(file, ct);
        var items = JsonSerializer.Deserialize<List<MediaItem>>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidDataException("Catalog seed file did not contain a JSON array.");
        db.MediaItems.AddRange(items);
        await db.SaveChangesAsync(ct);
    }
}
