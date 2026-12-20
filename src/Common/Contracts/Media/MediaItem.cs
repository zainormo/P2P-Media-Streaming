namespace Common.Contracts.Media;

public record MediaItem(
    string Id,
    string Title,
    string? Description,
    int? Year = null,
    string[]? Genres = null,
    string? PosterUrl = null,
    string? BackdropUrl = null,
    string? VideoId = null,
    int? MovieLensItemId = null,
    double RatingAvg = 0);
