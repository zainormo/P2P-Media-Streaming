using System.Security.Claims;
using Common.Contracts.Media;
using Microsoft.EntityFrameworkCore;
using Tracker.Infrastructure.Database;

namespace Tracker.Modules.Ratings;

public record RatingRequest(string? MediaId, int? MovieLensItemId, double Rating);

public static class RatingEndpoints
{
    public static void MapRatings(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ratings").RequireAuthorization();
        group.MapPost("/", async (RatingRequest request, ClaimsPrincipal user, AppDbContext db,
            RatingService service, CancellationToken ct) =>
        {
            var userId = ReadUserId(user);
            if (userId is null) return Results.Unauthorized();
            if ((request.MediaId is null) == (request.MovieLensItemId is null) || request.Rating is < 1 or > 5)
                return Results.BadRequest(new { error = "Supply exactly one mediaId or movieLensItemId and a rating from 1 to 5." });
            var item = request.MediaId is not null
                ? await db.MediaItems.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.MediaId, ct)
                : await db.MediaItems.AsNoTracking().FirstOrDefaultAsync(x => x.MovieLensItemId == request.MovieLensItemId, ct);
            if (item is null) return Results.NotFound(new { error = "Catalog item not found." });
            await service.SaveAsync(userId.Value, item.Id, item.MovieLensItemId, request.Rating, ct);
            return Results.Ok(new { mediaId = item.Id, item.MovieLensItemId, rating = request.Rating });
        });
        group.MapGet("/me", async (ClaimsPrincipal user, RatingService service, CancellationToken ct) =>
        {
            var userId = ReadUserId(user);
            if (userId is null) return Results.Unauthorized();
            return Results.Ok(await service.MineAsync(userId.Value, ct));
        });
    }

    static Guid? ReadUserId(ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return Guid.TryParse(id, out var value) ? value : null;
    }
}
