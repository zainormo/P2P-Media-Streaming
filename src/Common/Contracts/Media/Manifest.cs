namespace Common.Contracts.Media;

public record Manifest(
    string MediaId,
    string FileName,
    long Size,
    int ChunkSize,
    int ChunkCount,
    string[] ChunkHashes)
{
    public static bool IsValidMediaId(string? mediaId) =>
        !string.IsNullOrWhiteSpace(mediaId) &&
        mediaId is not ("." or "..") &&
        mediaId.Length <= 64 &&
        mediaId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static bool IsValidHash(string? hash) =>
        hash is { Length: 64 } && hash.All(Uri.IsHexDigit);

    public static int ExpectedChunkCount(long size, int chunkSize)
    {
        if (size <= 0 || chunkSize <= 0) return 0;
        var count = ((size - 1) / chunkSize) + 1;
        return count > int.MaxValue ? -1 : (int)count;
    }

    public bool IsValid(out string error)
    {
        if (!IsValidMediaId(MediaId))
        {
            error = "Invalid MediaId. Use 1-64 ASCII letters, digits, '-' or '_'.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(FileName) ||
            FileName.Contains('/') ||
            FileName.Contains('\\') ||
            FileName is "." or "..")
        {
            error = "Invalid FileName.";
            return false;
        }

        if (Size <= 0)
        {
            error = "Size must be greater than 0.";
            return false;
        }

        if (ChunkSize <= 0)
        {
            error = "ChunkSize must be greater than 0.";
            return false;
        }

        var expectedCount = ExpectedChunkCount(Size, ChunkSize);
        if (ChunkCount <= 0 || ChunkCount != expectedCount)
        {
            error = $"ChunkCount ({ChunkCount}) must equal ceil(Size / ChunkSize) ({expectedCount}).";
            return false;
        }

        if (ChunkHashes is null || ChunkHashes.Length != ChunkCount)
        {
            error = $"ChunkHashes length ({ChunkHashes?.Length ?? 0}) must equal ChunkCount ({ChunkCount}).";
            return false;
        }

        if (!ChunkHashes.All(IsValidHash))
        {
            error = "Every entry in ChunkHashes must be a 64-character hex SHA-256 hash.";
            return false;
        }

        error = "";
        return true;
    }

    public bool ContentEquals(Manifest other) =>
        string.Equals(MediaId, other.MediaId, StringComparison.Ordinal) &&
        string.Equals(FileName, other.FileName, StringComparison.Ordinal) &&
        Size == other.Size &&
        ChunkSize == other.ChunkSize &&
        ChunkCount == other.ChunkCount &&
        ChunkHashes.SequenceEqual(other.ChunkHashes, StringComparer.OrdinalIgnoreCase);
}

