using Poker.Application.Authorization;
using Poker.Domain.Authorization;

namespace Poker.Application.Groups;

/// <summary>Current group configuration and its concurrency version.</summary>
public sealed record GroupSettings(
    Guid Id,
    string Name,
    string CurrencyCode,
    string TimeZoneId,
    decimal DefaultBuyInAmount,
    long DefaultPointsPerBuyIn,
    PlayerEntryMode PlayerEntryMode,
    bool IsArchived,
    long SettingsVersion);

public sealed record GroupSettingsInput(
    string? Name,
    string? CurrencyCode,
    string? TimeZoneId,
    decimal? DefaultBuyInAmount,
    long? DefaultPointsPerBuyIn,
    PlayerEntryMode? PlayerEntryMode,
    long? ExpectedVersion);

/// <summary>A group profile without contact or account identifiers.</summary>
public sealed record GroupProfile(Guid Id, string DisplayName, bool IsAccountless, long Version);

public enum GroupCommandStatus
{
    Succeeded,
    NotFound,
    Forbidden,
    Conflict,
    Invalid,
}

public sealed record GroupResult<T>(
    GroupCommandStatus Status,
    T? Value = default,
    IReadOnlyDictionary<string, string[]>? Errors = null);

public interface IGroupStore
{
    Task<IReadOnlyList<GroupSettings>> ListAsync(ActorIdentity actor, CancellationToken cancellationToken);
    Task<GroupSettings?> GetAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken);
    Task<GroupResult<GroupSettings>> CreateAsync(ActorIdentity actor, GroupSettingsInput input, string correlationId, CancellationToken cancellationToken);
    Task<GroupResult<GroupSettings>> UpdateAsync(ActorIdentity actor, Guid groupId, GroupSettingsInput input, string correlationId, CancellationToken cancellationToken);
    Task<GroupResult<IReadOnlyList<GroupProfile>>> ListProfilesAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken);
    Task<GroupResult<GroupProfile>> SaveProfileAsync(ActorIdentity actor, Guid groupId, Guid? profileId, string displayName, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
}

public interface IGroupService
{
    Task<IReadOnlyList<GroupSettings>> ListAsync(ActorIdentity actor, CancellationToken cancellationToken);
    Task<GroupSettings?> GetAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken);
    Task<GroupResult<GroupSettings>> CreateAsync(ActorIdentity actor, GroupSettingsInput input, string correlationId, CancellationToken cancellationToken);
    Task<GroupResult<GroupSettings>> UpdateAsync(ActorIdentity actor, Guid groupId, GroupSettingsInput input, string correlationId, CancellationToken cancellationToken);
    Task<GroupResult<IReadOnlyList<GroupProfile>>> ListProfilesAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken);
    Task<GroupResult<GroupProfile>> SaveProfileAsync(ActorIdentity actor, Guid groupId, Guid? profileId, string? displayName, long? expectedVersion, string correlationId, CancellationToken cancellationToken);
}
