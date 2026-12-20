using Xunit;
using System.Security.Cryptography;
using Common.Protocol;
using Microsoft.Extensions.Configuration;
using Peer.Modules.Chunks;

namespace Peer.Tests;

public class ChunkStoreTests
{
    [Fact]
    public async Task ImportAndReadChunksPreservesDataAndManifestHashes()
    {
        var root = Path.Combine(Path.GetTempPath(), "p2p-chunk-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var input = Path.Combine(root, "source.bin");
            var bytes = RandomNumberGenerator.GetBytes(Constants.ChunkSize + 37);
            await File.WriteAllBytesAsync(input, bytes);
            var store = CreateStore(Path.Combine(root, "peer"));
            var manifest = await store.ImportAsync("unit-test", input, CancellationToken.None);
            Assert.Equal(2, manifest.ChunkCount);
            Assert.True(ChunkStore.VerifyHash((await store.ReadAsync("unit-test", 0, default))!, manifest.ChunkHashes[0]));
            Assert.True(ChunkStore.VerifyHash((await store.ReadAsync("unit-test", 1, default))!, manifest.ChunkHashes[1]));
            var reconstructed = (await store.ReadAsync("unit-test", 0, default))!
                .Concat((await store.ReadAsync("unit-test", 1, default))!).ToArray();
            Assert.Equal(bytes, reconstructed);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void ManifestHashVerificationRejectsCorruption()
    {
        var bytes = RandomNumberGenerator.GetBytes(100);
        var hash = ChunkStore.ComputeHash(bytes);
        Assert.True(ChunkStore.VerifyHash(bytes, hash));
        bytes[20] ^= 0xff;
        Assert.False(ChunkStore.VerifyHash(bytes, hash));
        Assert.False(ChunkStore.VerifyHash(bytes, "not-a-hash"));
    }

    internal static ChunkStore CreateStore(string directory) => new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Peer:DataDir"] = directory })
        .Build());
}
