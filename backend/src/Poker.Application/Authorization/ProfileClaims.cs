namespace Poker.Application.Authorization;

public sealed record ClaimContact(string? Email, string? Mobile);
public sealed record SaveClaimContact(string? Email, string? Mobile, long ExpectedVersion);
public sealed record ClaimCode(string Code);
public sealed record StartClaim(string Code, string Contact);
public sealed record ClaimReceipt(Guid RequestId);
public sealed record VerifyClaim(Guid RequestId, string Token);
public sealed record ClaimCandidate(Guid ProfileId, string DisplayName, long Version);
public sealed record PendingClaim(Guid RequestId, Guid AccountId, IReadOnlyList<ClaimCandidate> Candidates, DateTimeOffset ExpiresAt);
public sealed record ClaimDecision(bool Approve, Guid? ProfileId, long? ProfileVersion, bool ConfirmIdentity);
public sealed record ClaimManagement(string? Code, IReadOnlyList<PendingClaim> Requests);

public interface IProfileClaims
{
    Task<InvitationResult<ClaimManagement>> ListClaimsAsync(ActorIdentity actor, Guid groupId, CancellationToken ct);
    Task<InvitationResult<ClaimCode>> RotateCodeAsync(ActorIdentity actor, Guid groupId, string correlation, CancellationToken ct);
    Task<InvitationResult<bool>> SaveContactAsync(ActorIdentity actor, Guid groupId, Guid profileId, SaveClaimContact request, string correlation, CancellationToken ct);
    Task<InvitationResult<ClaimReceipt>> StartClaimAsync(ActorIdentity actor, StartClaim request, CancellationToken ct);
    Task<InvitationResult<bool>> VerifyClaimAsync(ActorIdentity actor, VerifyClaim request, string correlation, CancellationToken ct);
    Task<InvitationResult<bool>> DecideClaimAsync(ActorIdentity actor, Guid groupId, Guid requestId, ClaimDecision request, string correlation, CancellationToken ct);
}
