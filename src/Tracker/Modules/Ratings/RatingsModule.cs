using Tracker.Core;
using Tracker.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Tracker.Modules.Ratings;

public class RatingsModule : IModule
{
    public void Register(IServiceCollection services, IConfiguration config) => services.AddScoped<RatingService>();
    public void Map(IEndpointRouteBuilder app) => app.MapRatings();
}

public class UserRating
{
    public Guid UserId { get; set; }
    public string MediaId { get; set; } = "";
    public int? MovieLensItemId { get; set; }
    public double Rating { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class RatingService(AppDbContext db)
{
    public async Task<bool> SaveAsync(Guid userId, string mediaId, int? movieLensItemId, double value, CancellationToken ct)
    {
        var row = await db.Set<UserRating>().FindAsync([userId, mediaId], ct);
        if (row is null)
        {
            row = new UserRating { UserId = userId, MediaId = mediaId };
            db.Add(row);
        }
        row.MovieLensItemId = movieLensItemId;
        row.Rating = value;
        row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public Task<List<UserRating>> MineAsync(Guid userId, CancellationToken ct) =>
        db.Set<UserRating>().AsNoTracking().Where(x => x.UserId == userId).OrderBy(x => x.UpdatedAt).ToListAsync(ct);
}

public class UserRatingConfiguration : IEntityTypeConfiguration<UserRating>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<UserRating> builder)
    {
        builder.HasKey(x => new { x.UserId, x.MediaId });
        builder.Property(x => x.Rating).IsRequired();
        builder.HasIndex(x => x.MovieLensItemId);
    }
}
