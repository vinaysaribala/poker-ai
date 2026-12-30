namespace Poker.Infrastructure.Persistence.Entities;

public sealed class OwnershipTransferEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid InitiatorAccountId { get; set; }
    public Guid PreviousOwnerAccountId { get; set; }
    public Guid RecipientAccountId { get; set; }
    public long OwnerVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public string State { get; set; } = "Pending";
}
