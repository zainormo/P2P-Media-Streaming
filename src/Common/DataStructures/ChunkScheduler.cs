namespace Common.DataStructures;

/// <summary>
/// Rarest-first chunk scheduler backed by a MinHeap with lazy deletion of stale entries.
/// Prioritizes a sequential playback window starting at playbackCursor before falling back
/// to the globally rarest available chunk.
/// </summary>
public class ChunkScheduler
{
    readonly record struct HeapEntry(int ChunkIndex, int Rarity) : IComparable<HeapEntry>
    {
        public int CompareTo(HeapEntry other)
        {
            var rarityCmp = Rarity.CompareTo(other.Rarity);
            return rarityCmp != 0 ? rarityCmp : ChunkIndex.CompareTo(other.ChunkIndex);
        }
    }

    readonly MinHeap<HeapEntry> heap = new();
    readonly int[] availability;
    readonly bool[] completed;

    public int TotalChunks => availability.Length;

    public ChunkScheduler(int totalChunks)
    {
        if (totalChunks < 0)
            throw new ArgumentOutOfRangeException(nameof(totalChunks));

        availability = new int[totalChunks];
        completed = new bool[totalChunks];
    }

    public int GetRarity(int chunkIndex) => availability[chunkIndex];

    public bool IsCompleted(int chunkIndex) => completed[chunkIndex];

    public void MarkCompleted(int chunkIndex)
    {
        if (chunkIndex < 0 || chunkIndex >= completed.Length) return;
        completed[chunkIndex] = true;
        availability[chunkIndex] = 0; // Existing heap entries become stale and are skipped lazily.
    }

    /// <summary>
    /// Updates rarity counts for all chunks. Whenever a missing chunk's rarity changes
    /// (or becomes available), a new entry is pushed; older entries stay in the heap
    /// and are ignored on Pop (lazy deletion).
    /// </summary>
    public void UpdateAvailability(ReadOnlySpan<int> counts)
    {
        if (counts.Length != availability.Length)
            throw new ArgumentException($"Expected {availability.Length} counts, got {counts.Length}.", nameof(counts));

        for (var i = 0; i < counts.Length; i++)
        {
            if (completed[i]) continue;

            var count = Math.Max(0, counts[i]);
            if (count == availability[i]) continue;

            availability[i] = count;
            if (count > 0)
                heap.Push(new HeapEntry(i, count));
        }
    }

    /// <summary>
    /// Re-pushes a chunk into the heap if a download attempt failed temporarily.
    /// </summary>
    public void Requeue(int chunkIndex)
    {
        if (chunkIndex < 0 || chunkIndex >= availability.Length) return;
        if (completed[chunkIndex] || availability[chunkIndex] <= 0) return;
        heap.Push(new HeapEntry(chunkIndex, availability[chunkIndex]));
    }

    /// <summary>
    /// Selects the next chunk to download:
    /// 1) Sequential playback window [playbackCursor, playbackCursor + windowSize).
    /// 2) Rarest available chunk from the MinHeap (skipping completed and stale entries).
    /// </summary>
    public bool TryPickNext(
        int playbackCursor,
        int windowSize,
        ISet<int>? excluded,
        out int chunkIndex,
        out int rarity,
        out string reason)
    {
        var start = Math.Clamp(playbackCursor, 0, TotalChunks);
        var end = Math.Min(TotalChunks, start + Math.Max(0, windowSize));

        for (var i = start; i < end; i++)
        {
            if (completed[i] || availability[i] <= 0) continue;
            if (excluded is not null && excluded.Contains(i)) continue;

            chunkIndex = i;
            rarity = availability[i];
            reason = "sequential window";
            return true;
        }

        while (heap.TryPop(out var entry))
        {
            var i = entry.ChunkIndex;
            if (completed[i]) continue;                     // Lazy deletion: already downloaded.
            if (availability[i] <= 0) continue;             // Lazy deletion: no peer has it now.
            if (entry.Rarity != availability[i]) continue;  // Lazy deletion: stale rarity count.
            if (excluded is not null && excluded.Contains(i)) continue;

            chunkIndex = i;
            rarity = entry.Rarity;
            reason = "rarest-first";
            return true;
        }

        chunkIndex = -1;
        rarity = 0;
        reason = "";
        return false;
    }

    /// <summary>
    /// Rebuilds the heap with current availability for all incomplete chunks.
    /// </summary>
    public void RebuildHeap()
    {
        heap.Clear();
        for (var i = 0; i < availability.Length; i++)
        {
            if (!completed[i] && availability[i] > 0)
                heap.Push(new HeapEntry(i, availability[i]));
        }
    }
}

