using System.Net;
using System.Net.Http.Json;
using Common.Contracts.Media;
using Common.Contracts.Peers;

namespace Peer.Modules.Tracker;

public class TrackerClient(HttpClient http)
{
    public Task RegisterAsync(PeerInfo peer, CancellationToken ct) =>
        http.PostAsJsonAsync("api/peers", peer, ct);

    public Task AnnounceAsync(AnnounceRequest request, CancellationToken ct) =>
        http.PostAsJsonAsync("api/swarm/announce", request, ct);

    public async Task<List<AnnounceRequest>> SwarmAsync(string mediaId, CancellationToken ct) =>
        await http.GetFromJsonAsync<List<AnnounceRequest>>($"api/swarm/{mediaId}", ct) ?? new();

    public Task<HttpResponseMessage> PublishManifestAsync(Manifest manifest, CancellationToken ct) =>
        http.PostAsJsonAsync($"api/media/{manifest.MediaId}/manifest", manifest, ct);

    public async Task<Manifest?> GetManifestAsync(string mediaId, CancellationToken ct)
    {
        using var response = await http.GetAsync($"api/media/{mediaId}/manifest", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Manifest>(ct);
    }
}
