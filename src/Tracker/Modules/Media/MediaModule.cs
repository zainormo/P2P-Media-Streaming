using Tracker.Core;

namespace Tracker.Modules.Media;

public class MediaModule : IModule
{
    public void Register(IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<MediaService>();
        services.AddSingleton<ManifestService>();
    }
    public void Map(IEndpointRouteBuilder app) => app.MapMedia();
}
