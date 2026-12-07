namespace Fra.Core.Protocol;

public enum MessageType
{
    SessionRequest = 1,
    ConsentDecision = 2,
    SessionAccepted = 3,
    SessionRejected = 4,
    Heartbeat = 5
}
