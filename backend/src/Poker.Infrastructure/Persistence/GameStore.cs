using System.Data;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Application.Games;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Infrastructure.Persistence;

public sealed partial class GameStore(PokerDbContext db, IGroupMembershipStore membershipStore,
    IFinancialCommandTransaction commands) : IGameStore, IBuyIns, IExpenses
{
    public Task<IReadOnlyList<GameView>> ListAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken) =>
        ReadGamesAsync(actor, groupId, null, cancellationToken);

    public async Task<GameView?> GetAsync(ActorIdentity actor, Guid groupId, Guid gameId, CancellationToken cancellationToken) =>
        (await ReadGamesAsync(actor, groupId, gameId, cancellationToken)).SingleOrDefault();

    private async Task<IReadOnlyList<GameView>> ReadGamesAsync(
        ActorIdentity actor, Guid groupId, Guid? gameId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var access = await membershipStore.GetAccessStateAsync(actor, groupId, ct);
        if (access is null) return [];
        var all = GroupAuthorizationPolicy.Evaluate(access.Role, GroupOperation.ReadGroupData,
            access.PlayerEntryMode, access.OrganizerPermissions, true, access.IsArchived) == GroupAccessDecision.Allowed;
        var query = db.Games.AsNoTracking().Where(game => game.GroupId == groupId);
        if (gameId is not null) query = query.Where(game => game.Id == gameId);
        if (!all)
            query = query.Where(game => db.GameParticipants.Any(p =>
                p.GameId == game.Id && p.Profile.AccountId == access.AccountId));
        var games = await query.OrderByDescending(game => game.StartedAt).ThenBy(game => game.Id).ToArrayAsync(ct);
        var views = await ViewsAsync(games, ct);
        await transaction.CommitAsync(ct);
        return views;
    }

    public async Task<GameResult<GameView>> CreateAsync(ActorIdentity actor, Guid groupId, CreateGameInput input, string correlationId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, cancellationToken);
        if (group is null || account is null || membership is null)
            return new(GameCommandStatus.NotFound);
        if (input.ExpectedGroupVersion is long expectedVersion
            && (group.SettingsVersion != expectedVersion || group.SettingsVersion == long.MaxValue))
            return new(GameCommandStatus.Conflict);
        if (GroupAuthorizationPolicy.Evaluate(membership.Role, GroupOperation.CreateGames,
                group.PlayerEntryMode, membership.OrganizerPermissions, true, group.IsArchived) != GroupAccessDecision.Allowed)
            return new(GameCommandStatus.Forbidden);

        var profiles = await db.Profiles
            .Where(profile => profile.GroupId == groupId
                && input.ParticipantProfileIds.Contains(profile.Id))
            .ToArrayAsync(cancellationToken);
        if (profiles.Length != input.ParticipantProfileIds.Count)
            return new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
            {
                ["participantProfileIds"] = ["Every participant must be a profile in this group."],
            });
        if (input.HostProfileId is Guid hostId && !profiles.Any(profile => profile.Id == hostId))
            return new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
            {
                ["hostProfileId"] = ["The host must be a participant in this game."],
            });
        var effectiveHostProfileId = input.HostProfileId
            ?? profiles.Where(profile => profile.AccountId == account.Id)
                .Select(profile => (Guid?)profile.Id)
                .FirstOrDefault();

        var game = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            CurrencyCode = group.CurrencyCode,
            TimeZoneId = group.TimeZoneId,
            BuyInAmount = group.DefaultBuyInAmount,
            PointsPerBuyIn = group.DefaultPointsPerBuyIn,
            State = GameState.Active,
            StartedAt = DateTimeOffset.UtcNow,
            RowVersion = 1,
        };
        db.Games.Add(game);
        if (!RealtimeOutboxWriter.TryRecord(
            db,
            group,
            "game",
            game.Id,
            game.RowVersion))
        {
            return new(GameCommandStatus.Conflict);
        }

        var joinOrder = 1;
        var participantOrder = input.ParticipantProfileIds
            .Select((profileId, index) => (profileId, index))
            .ToDictionary(item => item.profileId, item => item.index);
        foreach (var profile in profiles.OrderBy(profile => participantOrder[profile.Id]))
        {
            db.GameParticipants.Add(new GameParticipantEntity
            {
                Id = Guid.NewGuid(),
                GameId = game.Id,
                ProfileId = profile.Id,
                GroupId = groupId,
                JoinOrder = joinOrder++,
                IsHost = effectiveHostProfileId == profile.Id,
                LifecycleState = ParticipantLifecycleState.Active,
            });
        }

        Audit(account.Id, groupId, "game.created", game.Id, game.RowVersion, correlationId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(GameCommandStatus.Succeeded, (await ViewsAsync([game], cancellationToken))[0]);
    }

    public async Task<GameResult<GameView>> TransitionAsync(ActorIdentity actor, Guid groupId, Guid gameId, string operation, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, cancellationToken);
        if (group is null || account is null || membership is null)
            return new(GameCommandStatus.NotFound);

        var domainOperation = operation switch
        {
            "start" => GroupOperation.CreateGames,
            "end" => GroupOperation.FinalizeSettlements,
            "reopen" => GroupOperation.ReopenSettledGames,
            "archive" or "restore" => GroupOperation.ArchiveOrDeleteEligibleGames,
            _ => GroupOperation.CreateGames,
        };
        if (GroupAuthorizationPolicy.Evaluate(membership.Role, domainOperation,
                group.PlayerEntryMode, membership.OrganizerPermissions, true, group.IsArchived) != GroupAccessDecision.Allowed)
            return new(GameCommandStatus.Forbidden);

        var game = await db.Games.SingleOrDefaultAsync(
            item => item.Id == gameId && item.GroupId == groupId, cancellationToken);
        if (game is null)
            return new(GameCommandStatus.NotFound);
        if (game.RowVersion != expectedVersion || game.RowVersion == long.MaxValue)
            return new(GameCommandStatus.Conflict);

        switch (operation)
        {
            case "start":
                return new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
                {
                    ["state"] = ["This game is already active and cannot be started again."],
                });
            case "end":
                if (game.State != GameState.Active)
                    return InvalidTransition(game.State, "end");
                if (await db.GameParticipants.CountAsync(item => item.GameId == gameId, cancellationToken) < 2)
                    return new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
                    {
                        ["participants"] = ["At least two participants are required to finalize a game."],
                    });
                if (await db.FinancialEntries.AnyAsync(entry => entry.GameId == gameId, cancellationToken))
                    return new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
                    {
                        ["settlement"] = ["Games with financial entries require settlement before finalization."],
                    });
                game.State = GameState.Finalized;
                game.EndedAt = DateTimeOffset.UtcNow;
                break;
            case "reopen":
                if (game.State != GameState.Finalized)
                    return InvalidTransition(game.State, "reopen");
                game.State = GameState.Active;
                game.EndedAt = null;
                break;
            case "archive":
                if (game.State == GameState.Archived)
                    return InvalidTransition(game.State, "archive");
                game.ArchivedFromState = game.State;
                game.State = GameState.Archived;
                break;
            case "restore":
                if (game.State != GameState.Archived)
                    return InvalidTransition(game.State, "restore");
                game.State = game.ArchivedFromState ?? GameState.Active;
                game.ArchivedFromState = null;
                break;
        }

        game.RowVersion++;
        if (!RealtimeOutboxWriter.TryRecord(
            db,
            group,
            "game",
            game.Id,
            game.RowVersion + 1))
        {
            return new(GameCommandStatus.Conflict);
        }
        Audit(account.Id, groupId, $"game.{operation}", game.Id, game.RowVersion, correlationId);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(GameCommandStatus.Conflict);
        }
        return new(GameCommandStatus.Succeeded, (await ViewsAsync([game], cancellationToken))[0]);
    }

    public async Task<GameResult<GameView>> AddParticipantAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid profileId, bool isHost, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, cancellationToken);
        if (group is null || account is null || membership is null)
            return new(GameCommandStatus.NotFound);
        if (GroupAuthorizationPolicy.Evaluate(membership.Role, GroupOperation.AddPlayersToGames,
                group.PlayerEntryMode, membership.OrganizerPermissions, true, group.IsArchived) != GroupAccessDecision.Allowed)
            return new(GameCommandStatus.Forbidden);

        var game = await db.Games.SingleOrDefaultAsync(
            item => item.Id == gameId && item.GroupId == groupId, cancellationToken);
        if (game is null)
            return new(GameCommandStatus.NotFound);
        if (game.State != GameState.Active)
            return InvalidTransition(game.State, "add participant");
        if (game.RowVersion != expectedVersion || game.RowVersion == long.MaxValue)
            return new(GameCommandStatus.Conflict);

        var profile = await db.Profiles.SingleOrDefaultAsync(
            item => item.Id == profileId && item.GroupId == groupId, cancellationToken);
        if (profile is null)
            return new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
            {
                ["profileId"] = ["Select a profile in this group."],
            });
        if (await db.GameParticipants.AnyAsync(item => item.GameId == gameId && item.ProfileId == profileId, cancellationToken))
            return new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
            {
                ["profileId"] = ["This profile is already a participant."],
            });

        var nextJoinOrder = await db.GameParticipants
            .Where(item => item.GameId == gameId)
            .Select(item => (int?)item.JoinOrder)
            .MaxAsync(cancellationToken) ?? 0;
        if (isHost)
        {
            await db.GameParticipants.Where(item => item.GameId == gameId && item.IsHost)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsHost, false), cancellationToken);
        }
        db.GameParticipants.Add(new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GameId = gameId,
            ProfileId = profileId,
            GroupId = groupId,
            JoinOrder = nextJoinOrder + 1,
            IsHost = isHost,
            LifecycleState = ParticipantLifecycleState.Active,
        });

        game.RowVersion++;
        if (!RealtimeOutboxWriter.TryRecord(
            db,
            group,
            "game",
            game.Id,
            game.RowVersion + 1))
        {
            return new(GameCommandStatus.Conflict);
        }
        Audit(account.Id, groupId, "game.participant.added", profileId, game.RowVersion, correlationId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(GameCommandStatus.Succeeded, (await ViewsAsync([game], cancellationToken))[0]);
    }

    public async Task<GameResult<GameView>> RemoveParticipantAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid participantId, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, cancellationToken);
        if (group is null || account is null || membership is null)
            return new(GameCommandStatus.NotFound);
        if (GroupAuthorizationPolicy.Evaluate(membership.Role, GroupOperation.AddPlayersToGames,
                group.PlayerEntryMode, membership.OrganizerPermissions, true, group.IsArchived) != GroupAccessDecision.Allowed)
            return new(GameCommandStatus.Forbidden);

        var game = await db.Games.SingleOrDefaultAsync(
            item => item.Id == gameId && item.GroupId == groupId, cancellationToken);
        if (game is null)
            return new(GameCommandStatus.NotFound);
        if (game.State != GameState.Active)
            return InvalidTransition(game.State, "remove participant");
        if (game.RowVersion != expectedVersion || game.RowVersion == long.MaxValue)
            return new(GameCommandStatus.Conflict);

        var participant = await db.GameParticipants.SingleOrDefaultAsync(
            item => item.Id == participantId && item.GameId == gameId && item.GroupId == groupId, cancellationToken);
        if (participant is null)
            return new(GameCommandStatus.NotFound);

        if (await db.FinancialEntries.AnyAsync(entry => entry.ParticipantId == participantId, cancellationToken)
            || await db.ExpenseContributors.AnyAsync(
                contributor => contributor.ParticipantId == participantId
                    && contributor.GameId == gameId,
                cancellationToken)
            || await db.GameExpenseDefaultContributors.AnyAsync(
                contributor => contributor.ParticipantId == participantId
                    && contributor.GameId == gameId,
                cancellationToken))
            return new(GameCommandStatus.Conflict);

        var participantAccountId = await db.Profiles
            .Where(item => item.Id == participant.ProfileId && item.GroupId == groupId)
            .Select(item => item.AccountId)
            .SingleAsync(cancellationToken);
        db.GameParticipants.Remove(participant);
        game.RowVersion++;
        if (!RealtimeOutboxWriter.TryRecord(
            db,
            group,
            "game",
            game.Id,
            game.RowVersion + 1)
            || (participantAccountId is Guid affectedAccountId
                && !RealtimeOutboxWriter.TryRecord(db, group, "membership", affectedAccountId, 0)))
        {
            return new(GameCommandStatus.Conflict);
        }
        Audit(account.Id, groupId, "game.participant.removed", participant.ProfileId, game.RowVersion, correlationId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(GameCommandStatus.Succeeded, (await ViewsAsync([game], cancellationToken))[0]);
    }

    public async Task<GameResult<GameView>> SetHostAsync(ActorIdentity actor, Guid groupId, Guid gameId, Guid? participantId, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var (group, account, membership) = await LockAccessAsync(actor, groupId, cancellationToken);
        if (group is null || account is null || membership is null)
            return new(GameCommandStatus.NotFound);
        if (GroupAuthorizationPolicy.Evaluate(membership.Role, GroupOperation.AddPlayersToGames,
                group.PlayerEntryMode, membership.OrganizerPermissions, true, group.IsArchived) != GroupAccessDecision.Allowed)
            return new(GameCommandStatus.Forbidden);

        var game = await db.Games.SingleOrDefaultAsync(
            item => item.Id == gameId && item.GroupId == groupId, cancellationToken);
        if (game is null)
            return new(GameCommandStatus.NotFound);
        if (game.State != GameState.Active)
            return InvalidTransition(game.State, "change host");
        if (game.RowVersion != expectedVersion || game.RowVersion == long.MaxValue)
            return new(GameCommandStatus.Conflict);

        if (participantId is Guid id)
        {
            var participant = await db.GameParticipants.SingleOrDefaultAsync(
                item => item.Id == id && item.GameId == gameId && item.GroupId == groupId,
                cancellationToken);
            if (participant is null)
                return new(GameCommandStatus.NotFound);
        }

        await db.GameParticipants.Where(item => item.GameId == gameId && item.IsHost)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsHost, false), cancellationToken);
        if (participantId is Guid selectedId)
        {
            await db.GameParticipants.Where(item => item.Id == selectedId && item.GameId == gameId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.IsHost, true), cancellationToken);
        }

        game.RowVersion++;
        if (!RealtimeOutboxWriter.TryRecord(
            db,
            group,
            "game",
            game.Id,
            game.RowVersion + 1))
        {
            return new(GameCommandStatus.Conflict);
        }
        Audit(account.Id, groupId, participantId is null ? "game.host.cleared" : "game.host.changed",
            participantId ?? game.Id, game.RowVersion, correlationId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(GameCommandStatus.Succeeded, (await ViewsAsync([game], cancellationToken))[0]);
    }

    private async Task<bool> CanReadGameAsync(GroupAccessState access, Guid gameId, CancellationToken cancellationToken)
    {
        if (GroupAuthorizationPolicy.Evaluate(access.Role, GroupOperation.ReadGroupData,
                access.PlayerEntryMode, access.OrganizerPermissions, true, access.IsArchived) == GroupAccessDecision.Allowed)
            return true;

        return access.Role == GroupRole.Player && await db.GameParticipants.AsNoTracking().AnyAsync(
            participant => participant.GameId == gameId
                && participant.GroupId == access.GroupId
                && participant.Profile.AccountId == access.AccountId, cancellationToken);
    }

    private async Task<IReadOnlyList<GameView>> ViewsAsync(IReadOnlyCollection<GameEntity> games, CancellationToken cancellationToken)
    {
        if (games.Count == 0)
            return [];
        var gameIds = games.Select(game => game.Id).ToArray();
        var participants = await db.GameParticipants.AsNoTracking()
            .Where(participant => gameIds.Contains(participant.GameId))
            .Join(db.Profiles.AsNoTracking(),
                participant => participant.ProfileId,
                profile => profile.Id,
                (participant, profile) => new { participant, profile })
            .OrderBy(item => item.participant.GameId)
            .ThenBy(item => item.participant.JoinOrder)
            .ToArrayAsync(cancellationToken);

        return games.Select(game => new GameView(
            game.Id,
            game.GroupId,
            game.CurrencyCode,
            game.TimeZoneId,
            game.BuyInAmount,
            game.PointsPerBuyIn,
            game.State.ToString(),
            game.StartedAt,
            game.EndedAt,
            game.RowVersion,
            participants
                .Where(item => item.participant.GameId == game.Id)
                .Select(item => new GameParticipantView(
                    item.participant.Id,
                    item.participant.ProfileId,
                    item.profile.DisplayName,
                    item.participant.JoinOrder,
                    item.participant.IsHost))
                .ToArray())).ToArray();
    }

    private async Task<(PokerGroupEntity?, UserAccountEntity?, MembershipEntity?)> LockAccessAsync(
        ActorIdentity actor, Guid groupId, CancellationToken cancellationToken)
    {
        var group = await db.Groups.FromSqlInterpolated(
            $"SELECT * FROM \"poker_groups\" WHERE \"Id\" = {groupId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (group is null)
            return (null, null, null);
        var account = await db.UserAccounts.FromSqlInterpolated(
            $"SELECT * FROM \"user_accounts\" WHERE \"Issuer\" = {actor.Issuer} AND \"Subject\" = {actor.Subject} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (account is null || account.DeletedAt is not null)
            return (null, null, null);
        var membership = await db.Memberships.FromSqlInterpolated(
            $"SELECT * FROM \"memberships\" WHERE \"GroupId\" = {groupId} AND \"AccountId\" = {account.Id} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        return membership is null || membership.RevokedAt is not null
            ? (null, null, null) : (group, account, membership);
    }

    private void Audit(Guid accountId, Guid groupId, string operation, Guid targetId, long resourceVersion, string correlationId) =>
        db.AuditEvents.Add(new AuditEventEntity
        {
            Id = Guid.NewGuid(),
            ActorAccountId = accountId,
            TargetGroupId = groupId,
            Operation = operation,
            Target = targetId.ToString("N"),
            ResourceVersion = resourceVersion,
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = correlationId.Length <= 128 ? correlationId : correlationId[..128],
        });

    private static GameResult<GameView> InvalidTransition(GameState state, string operation) =>
        new(GameCommandStatus.Invalid, Errors: new Dictionary<string, string[]>
        {
            ["state"] = [$"Cannot {operation} a game in {state} state."],
        });
}
