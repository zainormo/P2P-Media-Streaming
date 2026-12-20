using Xunit;
using Common.DataStructures;

namespace Peer.Tests;

public class DataStructureTests
{
    [Fact]
    public void BloomFilterHasNoFalseNegativesAndLowFalsePositiveRate()
    {
        var filter = new BloomFilter(1000, 0.01);
        for (var i = 0; i < 1000; i++) filter.Add(i);
        for (var i = 0; i < 1000; i++) Assert.True(filter.MightContain(i));
        var falsePositives = Enumerable.Range(10000, 10000).Count(filter.MightContain);
        Assert.True(falsePositives < 300, $"False positive rate was {falsePositives / 10000.0:P2}");
    }

    [Fact]
    public void MinHeapPopsInAscendingOrder()
    {
        var heap = new MinHeap<int>();
        foreach (var value in new[] { 8, 2, 5, 1, 9, 3 }) heap.Push(value);
        Assert.Equal(new[] { 1, 2, 3, 5, 8, 9 }, Enumerable.Range(0, 6).Select(_ => heap.Pop()));
        Assert.True(heap.IsEmpty);
    }

    [Fact]
    public void SchedulerUsesPlaybackWindowThenRarestAvailableChunk()
    {
        var scheduler = new ChunkScheduler(5);
        scheduler.UpdateAvailability(new[] { 3, 1, 2, 0, 4 });
        Assert.True(scheduler.TryPickNext(2, 2, null, out var windowChunk, out _, out var windowReason));
        Assert.Equal(2, windowChunk);
        Assert.Equal("sequential window", windowReason);
        Assert.True(scheduler.TryPickNext(5, 0, null, out var rarest, out var rarity, out var reason));
        Assert.Equal(1, rarest);
        Assert.Equal(1, rarity);
        Assert.Equal("rarest-first", reason);
    }
}
