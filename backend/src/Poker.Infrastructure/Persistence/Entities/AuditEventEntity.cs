namespace Poker.Infrastructure.Persistence.Entities;

public sealed class AuditEventEntity
{
    public Guid Id { get; set; }
    public Guid? ActorAccountId { get; set; }
    public Guid? TargetGroupId { get; set; }
    public string Operation { get; set; } = "";
    public string Target { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public string CorrelationId { get; set; } = "";
    public long? ResourceVersion { get; set; }
    public string? PayloadFingerprint { get; set; }
    public UserAccountEntity? ActorAccount { get; set; }
    public PokerGroupEntity? TargetGroup { get; set; }
}
