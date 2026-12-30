namespace Poker.Infrastructure.Persistence.Entities;

public sealed class ProfileClaimEntity
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public Guid? GroupId { get; set; }
    public string ProtectedPayload { get; set; } = "";
    public string? ProtectedMessage { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public bool IsChallenge { get; set; } = true;
    public string State { get; set; } = "Challenge";
}
