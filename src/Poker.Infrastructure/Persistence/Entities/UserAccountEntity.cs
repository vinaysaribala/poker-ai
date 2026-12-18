namespace Poker.Infrastructure.Persistence.Entities;

public sealed class UserAccountEntity
{
    public Guid Id { get; set; }
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public DateTimeOffset? DeletedAt { get; set; }
}
