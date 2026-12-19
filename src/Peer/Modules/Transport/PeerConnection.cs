using System.Net.Sockets;
using System.Text;
using Common.Protocol;

namespace Peer.Modules.Transport;

public enum ChunkFetchStatus
{
    Found,
    NotFound,
    Failed
}

public record ChunkFetchResult(ChunkFetchStatus Status, byte[]? Data = null);

public static class PeerConnection
{
    public static async Task<ChunkFetchResult> FetchChunkAsync(string address, string mediaId, int index, CancellationToken ct)
    {
        var parts = address.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var port))
            return new ChunkFetchResult(ChunkFetchStatus.Failed);

        using var client = new TcpClient();
        await client.ConnectAsync(parts[0], port, ct);
        client.ReceiveTimeout = 5000;

        var stream = client.GetStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        using var reader = new BinaryReader(stream, Encoding.UTF8, true);

        writer.Write((byte)MessageType.ChunkRequest);
        writer.Write(mediaId);
        writer.Write(index);
        writer.Flush();

        var type = (MessageType)reader.ReadByte();
        if (type == MessageType.NotFound)
            return new ChunkFetchResult(ChunkFetchStatus.NotFound);

        if (type != MessageType.ChunkResponse)
            return new ChunkFetchResult(ChunkFetchStatus.Failed);

        var length = reader.ReadInt32();
        if (length is < 0 or > Constants.ChunkSize)
            return new ChunkFetchResult(ChunkFetchStatus.Failed);

        var data = reader.ReadBytes(length);
        return data.Length == length
            ? new ChunkFetchResult(ChunkFetchStatus.Found, data)
            : new ChunkFetchResult(ChunkFetchStatus.Failed);
    }
}
