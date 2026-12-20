using Xunit;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Common.Protocol;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Peer.Modules.Chunks;
using Peer.Modules.Transport;

namespace Peer.Tests;

public class PeerTransferIntegrationTests
{
    [Fact]
    public async Task TwoPeersRoundTripFramesAndRejectThenRefetchCorruptedChunk()
    {
        var root = Path.Combine(Path.GetTempPath(), "p2p-transfer-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var reserve = new TcpListener(IPAddress.Loopback, 0);
        reserve.Start();
        var port = ((IPEndPoint)reserve.LocalEndpoint).Port;
        reserve.Stop();

        var sourceDir = Path.Combine(root, "source");
        var source = ChunkStoreTests.CreateStore(sourceDir);
        var first = RandomNumberGenerator.GetBytes(2048);
        var second = RandomNumberGenerator.GetBytes(777);
        var bad = (byte[])first.Clone();
        bad[0] ^= 0xff;
        await source.WriteAsync("integration", 0, bad, default);
        await source.WriteAsync("integration", 1, second, default);
        var expectedHashes = new[] { ChunkStore.ComputeHash(first), ChunkStore.ComputeHash(second) };

        var hostBuilder = Host.CreateApplicationBuilder();
        hostBuilder.Configuration["Peer:Port"] = port.ToString();
        hostBuilder.Configuration["Peer:DataDir"] = sourceDir;
        hostBuilder.Services.AddSingleton(source);
        hostBuilder.Services.AddHostedService<PeerListener>();
        using var peer = hostBuilder.Build();

        try
        {
            await peer.StartAsync();
            var receiver = new List<byte[]>();
            var firstRead = await PeerConnection.FetchChunkAsync($"127.0.0.1:{port}", "integration", 0,
                TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), default);
            Assert.Equal(ChunkFetchStatus.Found, firstRead.Status);
            Assert.False(ChunkStore.VerifyHash(firstRead.Data!, expectedHashes[0]));

            // The peer corrects the stored chunk; the receiver retries the same index.
            await source.WriteAsync("integration", 0, first, default);
            var refetched = await PeerConnection.FetchChunkAsync($"127.0.0.1:{port}", "integration", 0,
                TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), default);
            Assert.Equal(ChunkFetchStatus.Found, refetched.Status);
            Assert.True(ChunkStore.VerifyHash(refetched.Data!, expectedHashes[0]));
            receiver.Add(refetched.Data!);

            var final = await PeerConnection.FetchChunkAsync($"127.0.0.1:{port}", "integration", 1,
                TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), default);
            Assert.True(ChunkStore.VerifyHash(final.Data!, expectedHashes[1]));
            receiver.Add(final.Data!);
            Assert.Equal(first.Concat(second), receiver.SelectMany(x => x));
            Assert.Equal(2, receiver.Count);
        }
        finally
        {
            await peer.StopAsync();
            Directory.Delete(root, true);
        }
    }
}
