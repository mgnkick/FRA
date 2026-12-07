using Fra.Core.Protocol;
using Fra.Core.Sessions;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var session = new SessionStateMachine();
Assert(session.State == SessionState.Created, "Initial state must be Created.");
Assert(!session.TryTransition(SessionState.Active), "Cannot jump directly to Active.");
Assert(session.TryTransition(SessionState.AwaitingConsent), "Request must enter consent state.");
var requested = SessionPermission.ViewScreen | SessionPermission.ControlInput | SessionPermission.UploadFiles;
Assert(!session.TryApprove(requested, SessionPermission.ControlInput), "ControlInput without ViewScreen must be rejected.");
Assert(!session.TryApprove(requested, requested | SessionPermission.Reboot), "Granting unrequested permissions must be rejected.");
Assert(session.TryApprove(requested, SessionPermission.ViewScreen | SessionPermission.ControlInput), "Valid consent must be accepted.");
Assert(session.TryTransition(SessionState.Connecting), "Approved session must connect.");
Assert(session.TryTransition(SessionState.Active), "Connecting session must become active.");
Assert(session.HasPermission(SessionPermission.ViewScreen), "ViewScreen should be active.");
Assert(!session.HasPermission(SessionPermission.UploadFiles), "Unapproved upload must remain disabled.");
Assert(session.TryTransition(SessionState.Ending), "Active session must be endable.");
Assert(session.GrantedPermissions == SessionPermission.None, "Permissions must be revoked on end.");
Assert(session.TryTransition(SessionState.Ended), "Ending session must finish.");
var envelope = new ProtocolEnvelope(ProtocolEnvelope.CurrentVersion, MessageType.SessionRequest, Guid.NewGuid(), 1, new byte[] {1,2,3});
Assert(envelope.IsValid(out _), "Valid envelope should pass.");
Assert(!(envelope with { SequenceNumber = 0 }).IsValid(out _), "Zero sequence must fail.");
Console.WriteLine("FRA Core tests passed.");
