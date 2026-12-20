using Common.Contracts.Media;

namespace Tracker.Modules.Media;

public static class MediaEndpoints
{
    public static void MapMedia(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/media").RequireAuthorization();

        group.MapGet("/", async (string? q, string? genre, MediaService service, CancellationToken ct) =>
            Results.Ok(await service.AllAsync(q, genre, ct)));

        group.MapGet("/{id}", async (string id, MediaService service, CancellationToken ct) =>
        {
            var item = await service.GetAsync(id, ct);
            return item is null ? Results.NotFound() : Results.Ok(item);
        });

        group.MapPost("/", async (MediaItem item, MediaService service, CancellationToken ct) =>
        {
            if (!Valid(item, out var error)) return Results.BadRequest(new { error });
            var created = await service.SaveAsync(item, ct);
            return created ? Results.Created($"/api/media/{item.Id}", item) : Results.Ok(item);
        }).RequireAuthorization(policy => policy.RequireRole("Admin"));

        group.MapPut("/{id}", async (string id, MediaItem item, MediaService service, CancellationToken ct) =>
        {
            if (!string.Equals(id, item.Id, StringComparison.Ordinal))
                return Results.BadRequest(new { error = "Route id must match item id." });
            if (!Valid(item, out var error)) return Results.BadRequest(new { error });
            await service.SaveAsync(item, ct);
            return Results.Ok(item);
        }).RequireAuthorization(policy => policy.RequireRole("Admin"));

        group.MapGet("/{id}/manifest", (string id, ManifestService service) =>
        {
            if (!Manifest.IsValidMediaId(id))
                return Results.BadRequest(new { error = "Invalid mediaId." });

            var manifest = service.Get(id);
            return manifest is null ? Results.NotFound() : Results.Ok(manifest);
        }).AllowAnonymous();

        group.MapPost("/{id}/manifest", (string id, Manifest manifest, ManifestService service) =>
        {
            if (!Manifest.IsValidMediaId(id) || !string.Equals(id, manifest.MediaId, StringComparison.Ordinal))
                return Results.BadRequest(new { error = "URL id must be valid and match manifest.MediaId." });

            if (!manifest.IsValid(out var error))
                return Results.BadRequest(new { error });

            return service.Save(manifest) switch
            {
                ManifestSaveResult.Saved => Results.Ok(new { status = "saved", mediaId = id }),
                ManifestSaveResult.Unchanged => Results.Ok(new { status = "unchanged", mediaId = id }),
                _ => Results.Conflict(new { error = "A different manifest already exists for this mediaId." })
            };
        }).AllowAnonymous();
    }

    static bool Valid(MediaItem item, out string? error)
    {
        if (!Manifest.IsValidMediaId(item.Id) || string.IsNullOrWhiteSpace(item.Title) || item.Title.Length > 200)
            error = "Id must be a safe media id and title must contain 1-200 characters.";
        else if (item.Description?.Length > 2000 || item.Year is < 1888 or > 2200 || item.RatingAvg is < 0 or > 5)
            error = "Description, year, or rating is outside the accepted range.";
        else if (item.Genres?.Length > 20 || item.Genres?.Any(g => string.IsNullOrWhiteSpace(g) || g.Length > 50) == true)
            error = "Genres must contain at most 20 non-empty names of at most 50 characters.";
        else if (item.VideoId is not null && !Manifest.IsValidMediaId(item.VideoId))
            error = "VideoId is invalid.";
        else if (!SafeUrl(item.PosterUrl) || !SafeUrl(item.BackdropUrl))
            error = "Poster and backdrop URLs must use HTTP or HTTPS.";
        else { error = null; return true; }
        return false;
    }

    static bool SafeUrl(string? value) => value is null ||
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
}
