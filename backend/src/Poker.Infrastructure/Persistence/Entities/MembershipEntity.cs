using Poker.Domain.Authorization;

namespace Poker.Infrastructure.Persistence.Entities;

public sealed class MembershipEntity
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid AccountId { get; set; }
    public GroupRole Role { get; set; }
    public long? OrganizerPermissions { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public PokerGroupEntity Group { get; set; } = null!;
    public UserAccountEntity Account { get; set; } = null!;
}
