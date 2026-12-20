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
    public static async Task<ChunkFetchResult> FetchChunkAsync(string address, string mediaId, int index,
        TimeSpan connectTimeout, TimeSpan readTimeout, CancellationToken ct)
    {
        var parts = address.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var port))
            return new ChunkFetchResult(ChunkFetchStatus.Failed);

        using var client = new TcpClient();
        using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            connectCts.CancelAfter(connectTimeout);
            await client.ConnectAsync(parts[0], port, connectCts.Token);
        }

        var stream = client.GetStream();
        using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        readCts.CancelAfter(readTimeout);
        await WriteInt32Async(stream, (int)MessageType.ChunkRequest, readCts.Token, oneByte: true);
        var id = Encoding.UTF8.GetBytes(mediaId);
        await Write7BitEncodedIntAsync(stream, id.Length, readCts.Token);
        await stream.WriteAsync(id, readCts.Token);
        await WriteInt32Async(stream, index, readCts.Token);

        var type = (MessageType)(await ReadInt32Async(stream, readCts.Token, oneByte: true));
        if (type == MessageType.NotFound)
            return new ChunkFetchResult(ChunkFetchStatus.NotFound);

        if (type != MessageType.ChunkResponse)
            return new ChunkFetchResult(ChunkFetchStatus.Failed);

        var length = await ReadInt32Async(stream, readCts.Token);
        if (length is < 0 or > Constants.ChunkSize)
            return new ChunkFetchResult(ChunkFetchStatus.Failed);

        var data = new byte[length];
        await stream.ReadExactlyAsync(data, readCts.Token);
        return new ChunkFetchResult(ChunkFetchStatus.Found, data);
    }

    static async Task WriteInt32Async(NetworkStream stream, int value, CancellationToken ct, bool oneByte = false)
    {
        var bytes = oneByte ? new[] { (byte)value } : BitConverter.GetBytes(value);
        await stream.WriteAsync(bytes, ct);
    }

    static async Task Write7BitEncodedIntAsync(NetworkStream stream, int value, CancellationToken ct)
    {
        var remaining = (uint)value;
        while (remaining >= 0x80)
        {
            await stream.WriteAsync(new[] { (byte)(remaining | 0x80) }, ct);
            remaining >>= 7;
        }
        await stream.WriteAsync(new[] { (byte)remaining }, ct);
    }

    static async Task<int> ReadInt32Async(NetworkStream stream, CancellationToken ct, bool oneByte = false)
    {
        var bytes = new byte[oneByte ? 1 : sizeof(int)];
        await stream.ReadExactlyAsync(bytes, ct);
        return oneByte ? bytes[0] : BitConverter.ToInt32(bytes);
    }
}
