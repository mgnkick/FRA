namespace Fra.Core.Protocol;

public sealed record ProtocolEnvelope(int ProtocolVersion, MessageType MessageType, Guid SessionId,
    long SequenceNumber, byte[] Payload)
{
    public const int CurrentVersion = 1;
    public const int MaxPayloadBytes = 1024 * 1024;

    public bool IsValid(out string error)
    {
        if (ProtocolVersion != CurrentVersion) { error = "Unsupported protocol version."; return false; }
        if (!Enum.IsDefined(MessageType)) { error = "Unknown message type."; return false; }
        if (SessionId == Guid.Empty) { error = "Session ID is required."; return false; }
        if (SequenceNumber < 1) { error = "Sequence number must be positive."; return false; }
        if (Payload is null || Payload.Length > MaxPayloadBytes) { error = "Payload is missing or too large."; return false; }
        error = string.Empty; return true;
    }
}
