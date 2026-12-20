using Tracker.Core;
using Tracker.Infrastructure;
using Tracker.Infrastructure.Database;
using Tracker.Modules.Media;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddModules(builder.Configuration);

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    db.Database.ExecuteSqlRaw("""
        CREATE TABLE IF NOT EXISTS "MediaItems" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_MediaItems" PRIMARY KEY,
            "Title" TEXT NOT NULL,
            "Description" TEXT NULL,
            "Year" INTEGER NULL,
            "Genres" TEXT NOT NULL,
            "PosterUrl" TEXT NULL,
            "BackdropUrl" TEXT NULL,
            "VideoId" TEXT NULL,
            "MovieLensItemId" INTEGER NULL,
            "RatingAvg" REAL NOT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_MediaItems_MovieLensItemId" ON "MediaItems" ("MovieLensItemId");
        CREATE TABLE IF NOT EXISTS "UserRating" (
            "UserId" TEXT NOT NULL,
            "MediaId" TEXT NOT NULL,
            "MovieLensItemId" INTEGER NULL,
            "Rating" REAL NOT NULL,
            "UpdatedAt" TEXT NOT NULL,
            CONSTRAINT "PK_UserRating" PRIMARY KEY ("UserId", "MediaId")
        );
        CREATE INDEX IF NOT EXISTS "IX_UserRating_MovieLensItemId" ON "UserRating" ("MovieLensItemId");
        """);
    await CatalogSeedLoader.SeedIfEmptyAsync(db, Path.Combine(AppContext.BaseDirectory, "Seed", "catalog.json"));
}

app.UseAuthentication();
app.UseAuthorization();
app.MapModules();
app.Run();
