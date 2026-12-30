namespace Poker.Application.Authorization;

public sealed record LocalOwnershipTransferOptions(bool Enabled);

public sealed record OwnershipTransferCandidate(Guid AccountId, string? ProfileName);

public sealed record OwnershipTransferView(
    Guid Id,
    Guid RecipientAccountId,
    Guid InitiatorAccountId,
    Guid PreviousOwnerAccountId,
    DateTimeOffset ExpiresAt);

public sealed record OwnershipTransferList(
    Guid CurrentAccountId,
    IReadOnlyList<OwnershipTransferCandidate> Candidates,
    IReadOnlyList<OwnershipTransferView> Requests);

public sealed record OwnershipTransferResult(
    MembershipCommandStatus Status,
    OwnershipTransferView? Transfer = null,
    Guid? PreviousOwnerAccountId = null);

public interface IOwnershipTransfers
{
    Task<OwnershipTransferList?> ListAsync(
        ActorIdentity actor, Guid groupId, CancellationToken cancellationToken);

    Task<OwnershipTransferResult> CreateAsync(
        ActorIdentity actor, Guid groupId, Guid recipientAccountId,
        string correlationId, CancellationToken cancellationToken);

    Task<OwnershipTransferResult> DecideAsync(
        ActorIdentity actor, Guid groupId, Guid transferId, bool accept,
        string correlationId, CancellationToken cancellationToken);

    Task<OwnershipTransferResult> CancelAsync(
        ActorIdentity actor, Guid groupId, Guid transferId,
        string correlationId, CancellationToken cancellationToken);
}
