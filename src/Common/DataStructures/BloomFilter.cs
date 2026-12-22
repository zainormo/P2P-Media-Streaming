using System.Text;

namespace Common.DataStructures;

/// <summary>
/// Hand-written Bloom filter backed by a byte[] bit array using double hashing
/// (h_i = (h1 + i * h2) mod m) with deterministic FNV-1a hashes so serialized
/// filters match across separate processes and machines.
/// </summary>
public class BloomFilter
{
    readonly byte[] bits;

    public int BitCount { get; }
    public int HashCount { get; }

    public BloomFilter(int expectedItems, double falsePositiveRate = 0.01)
    {
        if (expectedItems < 1)
            throw new ArgumentOutOfRangeException(nameof(expectedItems), "expectedItems must be at least 1.");
        if (falsePositiveRate <= 0 || falsePositiveRate >= 1 || double.IsNaN(falsePositiveRate))
            throw new ArgumentOutOfRangeException(nameof(falsePositiveRate), "falsePositiveRate must be between 0 and 1.");

        var m = (int)Math.Ceiling(-expectedItems * Math.Log(falsePositiveRate) / (Math.Log(2) * Math.Log(2)));
        m = Math.Max(8, m);
        var byteCount = (m + 7) / 8;

        bits = new byte[byteCount];
        BitCount = byteCount * 8;
        HashCount = Math.Max(1, (int)Math.Round((double)BitCount / expectedItems * Math.Log(2)));
    }

    BloomFilter(byte[] bits, int hashCount)
    {
        if (bits is null || bits.Length == 0)
            throw new ArgumentException("Bit array must be non-empty.", nameof(bits));
        if (hashCount < 1)
            throw new ArgumentOutOfRangeException(nameof(hashCount), "hashCount must be at least 1.");

        this.bits = (byte[])bits.Clone();
        BitCount = this.bits.Length * 8;
        HashCount = hashCount;
    }

    public void Add(int item) => Add(BitConverter.GetBytes(item));

    public void Add(string item) => Add(Encoding.UTF8.GetBytes(item));

    public void Add(ReadOnlySpan<byte> data)
    {
        var (h1, h2) = ComputeHashes(data);
        for (var i = 0; i < HashCount; i++)
        {
            var bitIndex = (int)(((ulong)h1 + (ulong)i * h2) % (ulong)BitCount);
            bits[bitIndex >> 3] |= (byte)(1 << (bitIndex & 7));
        }
    }

    public bool MightContain(int item) => MightContain(BitConverter.GetBytes(item));

    public bool MightContain(string item) => MightContain(Encoding.UTF8.GetBytes(item));

    public bool MightContain(ReadOnlySpan<byte> data)
    {
        var (h1, h2) = ComputeHashes(data);
        for (var i = 0; i < HashCount; i++)
        {
            var bitIndex = (int)(((ulong)h1 + (ulong)i * h2) % (ulong)BitCount);
            if ((bits[bitIndex >> 3] & (1 << (bitIndex & 7))) == 0)
                return false;
        }
        return true;
    }

    public byte[] ToBytes() => (byte[])bits.Clone();

    public string ToBase64() => Convert.ToBase64String(bits);

    public static BloomFilter FromBytes(byte[] bits, int hashCount) => new(bits, hashCount);

    public static BloomFilter FromBase64(string base64, int hashCount) =>
        new(Convert.FromBase64String(base64), hashCount);

    // Deterministic double hashing: two independent 32-bit FNV-1a seeds.
    static (uint H1, uint H2) ComputeHashes(ReadOnlySpan<byte> data)
    {
        var h1 = Fnv1a(data, 2166136261u);
        var h2 = Fnv1a(data, 2166136261u ^ 0x9e3779b9u);
        if (h2 == 0) h2 = 1u;
        return (h1, h2);
    }

    static uint Fnv1a(ReadOnlySpan<byte> data, uint offsetBasis)
    {
        const uint prime = 16777619u;
        var hash = offsetBasis;
        foreach (var b in data)
        {
            hash ^= b;
            hash *= prime;
        }
        return hash;
    }
}

