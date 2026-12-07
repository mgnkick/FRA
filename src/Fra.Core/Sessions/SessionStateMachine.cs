namespace Fra.Core.Sessions;

public sealed class SessionStateMachine
{
    public SessionState State { get; private set; } = SessionState.Created;
    public SessionPermission RequestedPermissions { get; private set; }
    public SessionPermission GrantedPermissions { get; private set; }

    public bool TryTransition(SessionState next)
    {
        var allowed = (State, next) switch
        {
            (SessionState.Created, SessionState.AwaitingConsent) => true,
            (SessionState.Created, SessionState.Failed) => true,
            (SessionState.AwaitingConsent, SessionState.Rejected) => true,
            (SessionState.AwaitingConsent, SessionState.Approved) => true,
            (SessionState.AwaitingConsent, SessionState.Expired) => true,
            (SessionState.Approved, SessionState.Connecting) => true,
            (SessionState.Connecting, SessionState.Active) => true,
            (SessionState.Active, SessionState.Ending) => true,
            (SessionState.Active, SessionState.Failed) => true,
            (SessionState.Connecting, SessionState.Failed) => true,
            (SessionState.Ending, SessionState.Ended) => true,
            _ => false
        };
        if (!allowed) return false;
        State = next;
        if (next is SessionState.Rejected or SessionState.Ending or SessionState.Ended or SessionState.Failed or SessionState.Expired)
            GrantedPermissions = SessionPermission.None;
        return true;
    }

    public bool TryApprove(SessionPermission requested, SessionPermission granted)
    {
        if (State != SessionState.AwaitingConsent) return false;
        if ((granted & ~requested) != 0) return false;
        if (granted.HasFlag(SessionPermission.ControlInput) && !granted.HasFlag(SessionPermission.ViewScreen)) return false;
        RequestedPermissions = requested;
        GrantedPermissions = granted;
        State = SessionState.Approved;
        return true;
    }

    public bool HasPermission(SessionPermission permission) => State == SessionState.Active && (GrantedPermissions & permission) == permission;
}
