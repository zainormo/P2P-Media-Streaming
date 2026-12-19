namespace Common.Protocol;

public enum MessageType : byte
{
    ChunkRequest = 1,
    ChunkResponse = 2,
    NotFound = 3
}
