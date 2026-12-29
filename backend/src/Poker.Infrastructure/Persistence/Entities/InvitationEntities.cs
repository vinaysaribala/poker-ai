using Poker.Application.Authorization;

namespace Poker.Infrastructure.Persistence.Entities;

public sealed class InvitationEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid? ProfileId { get; set; }
    public string TokenHash { get; set; } = "";
    public string? ProtectedEmail { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}

public sealed class InvitationRequestEntity
{
    public Guid Id { get; set; }
    public Guid InvitationId { get; set; }
    public Guid GroupId { get; set; }
    public Guid AccountId { get; set; }
    public bool ClaimProfile { get; set; }
    public InvitationRequestState State { get; set; }
    public string? ProofHash { get; set; }
    public DateTimeOffset? ProofExpiresAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class InvitationEmailEntity
{
    public Guid Id { get; set; }
    public Guid InvitationId { get; set; }
    public string ProtectedMessage { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CapturedAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
}
