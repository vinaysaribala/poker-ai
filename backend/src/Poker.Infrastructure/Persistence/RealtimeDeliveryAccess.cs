using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;

namespace Poker.Infrastructure.Persistence;

public sealed class RealtimeDeliveryAccess(IServiceScopeFactory scopes) : IRealtimeDeliveryAccess
{
    public async Task<IReadOnlyDictionary<Guid, RealtimeVisibility>> ReadAsync(
        Guid groupId, Guid[] accountIds, CancellationToken cancellationToken)
    {
        // Never retain a request's DbContext or its tracked membership across hub calls.
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var members = await db.Memberships.AsNoTracking()
            .Where(m => m.GroupId == groupId && accountIds.Contains(m.AccountId)
                && m.RevokedAt == null && m.Account.DeletedAt == null)
            .Select(m => new
            {
                m.AccountId,
                m.Role,
                m.Group.PlayerEntryMode,
                m.OrganizerPermissions,
                m.Group.IsArchived,
                Games = db.GameParticipants.Where(p => p.GroupId == groupId
                    && p.Profile.AccountId == m.AccountId).Select(p => p.GameId).ToArray(),
            })
            .ToArrayAsync(cancellationToken);

        var result = new Dictionary<Guid, RealtimeVisibility>();
        foreach (var member in members)
        {
            bool Allowed(GroupOperation operation) =>
                GroupAuthorizationPolicy.Evaluate(member.Role, operation, member.PlayerEntryMode,
                    member.OrganizerPermissions, true, member.IsArchived) == GroupAccessDecision.Allowed;
            if (Allowed(GroupOperation.ReadAccess))
            {
                result.Add(member.AccountId,
                    new RealtimeVisibility(Allowed(GroupOperation.ReadGroupData), member.Games.ToHashSet()));
            }
        }
        return result;
    }
}
