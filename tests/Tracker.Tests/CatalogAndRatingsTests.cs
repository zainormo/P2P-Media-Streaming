using Xunit;
using Common.Contracts.Media;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Tracker.Infrastructure.Database;
using Tracker.Modules.Media;
using Tracker.Modules.Ratings;

namespace Tracker.Tests;

public class CatalogAndRatingsTests
{
    [Fact]
    public void CatalogAndRatingsEndpointsAreMapped()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite("Data Source=:memory:"));
        builder.Services.AddScoped<MediaService>();
        builder.Services.AddSingleton<ManifestService>();
        builder.Services.AddScoped<RatingService>();
        using var app = builder.Build();
        app.MapMedia();
        app.MapRatings();
        IEndpointRouteBuilder endpointBuilder = app;
        var routes = endpointBuilder.DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText).ToArray();
        Assert.Contains("/api/media/", routes);
        Assert.Contains("/api/media/{id}", routes);
        Assert.Contains("/api/ratings/", routes);
        Assert.Contains("/api/ratings/me", routes);
    }

    [Fact]
    public async Task CatalogSearchGenreFilterAndItemLookupUseSqlite()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateDb(connection);
        await db.Database.EnsureCreatedAsync();
        var service = new MediaService(db);
        await service.SaveAsync(new MediaItem("ml-1", "Toy Story", "Demo card", 1995, ["Animation", "Comedy"],
            "https://image.tmdb.org/t/p/w500/poster.jpg", null, null, 1, 4.2));
        await service.SaveAsync(new MediaItem("ml-2", "Heat", "Demo card", 1995, ["Crime", "Drama"], null, null, null, 2, 4.0));

        Assert.Single(await service.AllAsync("toy", "Animation"));
        Assert.Single(await service.AllAsync(null, "Crime"));
        Assert.Equal("Toy Story", (await service.GetAsync("ml-1"))!.Title);
        Assert.Null(await service.GetAsync("../bad"));
    }

    [Fact]
    public async Task RatingsAreUpsertedAndScopedToUser()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateDb(connection);
        await db.Database.EnsureCreatedAsync();
        var service = new RatingService(db);
        var firstUser = Guid.NewGuid();
        var otherUser = Guid.NewGuid();
        await service.SaveAsync(firstUser, "ml-1", 1, 4, default);
        await service.SaveAsync(firstUser, "ml-1", 1, 5, default);
        await service.SaveAsync(otherUser, "ml-1", 1, 2, default);
        var mine = await service.MineAsync(firstUser, default);
        Assert.Single(mine);
        Assert.Equal(5, mine[0].Rating);
        Assert.Equal(1, mine[0].MovieLensItemId);
        Assert.Single(await service.MineAsync(otherUser, default));
    }

    static AppDbContext CreateDb(SqliteConnection connection) => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlite(connection).Options);
}
