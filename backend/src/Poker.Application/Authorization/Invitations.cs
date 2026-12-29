namespace Poker.Application.Authorization;

public enum InvitationStatus { Succeeded, NotFound, Forbidden, Invalid, Conflict, Unavailable }
public enum InvitationRequestState { AwaitingEmailProof, PendingApproval, Accepted, Rejected }

public sealed record CreateInvitationRequest(string? Email, Guid? ProfileId);
public sealed record InvitationCreated(Guid Id, string? Token, DateTimeOffset ExpiresAt);
public sealed record AcceptInvitationRequest(string Token, bool ClaimProfile);
public sealed record VerifyInvitationRequest(Guid RequestId, string Token);
public sealed record DecideInvitationRequest(
    bool Approve, bool IdentityVerified, Guid? ProfileId = null, long? ProfileVersion = null);
public sealed record InvitationAcceptance(Guid RequestId, InvitationRequestState State);
public sealed record InvitationSummary(Guid Id, DateTimeOffset ExpiresAt, bool IsEmail, bool IsRevoked, bool IsConsumed);
public sealed record InvitationRequestSummary(
    Guid Id, Guid ApplicantAccountId, string? ProfileName, Guid? ProfileId, long? ProfileVersion, DateTimeOffset ExpiresAt);
public sealed record InvitationManagement(
    bool RequireEmailApproval,
    IReadOnlyList<InvitationSummary> Invitations,
    IReadOnlyList<InvitationRequestSummary> Requests);
public sealed record InvitationPolicyRequest(bool RequireEmailApproval, long ExpectedVersion);
public sealed record InvitationPolicyUpdated(long SettingsVersion);
public sealed record InvitationResult<T>(InvitationStatus Status, T? Value = default);
public sealed record CapturedInvitationEmail(string Recipient, string Purpose, Guid ReferenceId, string Token);
public sealed record LocalInvitationOptions(bool Enabled);

public interface IInvitationProtection
{
    string Protect(string value);
    string Unprotect(string value);
}

public interface IInvitations
{
    Task<InvitationResult<InvitationManagement>> ReadAsync(ActorIdentity actor, Guid groupId, CancellationToken ct);
    Task<InvitationResult<InvitationCreated>> CreateAsync(ActorIdentity actor, Guid groupId, CreateInvitationRequest request, string correlationId, CancellationToken ct);
    Task<InvitationResult<bool>> RevokeAsync(ActorIdentity actor, Guid groupId, Guid invitationId, string correlationId, CancellationToken ct);
    Task<InvitationResult<InvitationPolicyUpdated>> SetPolicyAsync(ActorIdentity actor, Guid groupId, InvitationPolicyRequest request, string correlationId, CancellationToken ct);
    Task<InvitationResult<InvitationAcceptance>> AcceptAsync(ActorIdentity actor, AcceptInvitationRequest request, string correlationId, CancellationToken ct);
    Task<InvitationResult<InvitationAcceptance>> VerifyAsync(ActorIdentity actor, VerifyInvitationRequest request, string correlationId, CancellationToken ct);
    Task<InvitationResult<InvitationAcceptance>> DecideAsync(ActorIdentity actor, Guid groupId, Guid requestId, DecideInvitationRequest request, string correlationId, CancellationToken ct);
}
