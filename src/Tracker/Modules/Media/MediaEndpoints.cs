using Common.Contracts.Media;

namespace Tracker.Modules.Media;

public static class MediaEndpoints
{
    public static void MapMedia(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/media").RequireAuthorization();

        group.MapGet("/", (MediaService service) => service.All());

        group.MapPost("/", (MediaItem item, MediaService service) =>
        {
            service.Add(item);
            return Results.Created($"/api/media/{item.Id}", item);
        });

        group.MapGet("/{id}/manifest", (string id, MediaService service) =>
        {
            if (!Manifest.IsValidMediaId(id))
                return Results.BadRequest(new { error = "Invalid mediaId." });

            var manifest = service.GetManifest(id);
            return manifest is null ? Results.NotFound() : Results.Ok(manifest);
        }).AllowAnonymous();

        group.MapPost("/{id}/manifest", (string id, Manifest manifest, MediaService service) =>
        {
            if (!Manifest.IsValidMediaId(id) || !string.Equals(id, manifest.MediaId, StringComparison.Ordinal))
                return Results.BadRequest(new { error = "URL id must be valid and match manifest.MediaId." });

            if (!manifest.IsValid(out var error))
                return Results.BadRequest(new { error });

            return service.SaveManifest(manifest) switch
            {
                ManifestSaveResult.Saved => Results.Ok(new { status = "saved", mediaId = id }),
                ManifestSaveResult.Unchanged => Results.Ok(new { status = "unchanged", mediaId = id }),
                _ => Results.Conflict(new { error = "A different manifest already exists for this mediaId." })
            };
        }).AllowAnonymous();
    }
}
