namespace Poker.Infrastructure.Persistence.Entities;

public sealed class RealtimeOutboxEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public string ResourceType { get; set; } = "";
    public Guid? ResourceId { get; set; }
    public long GroupVersion { get; set; }
    public long ResourceVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
