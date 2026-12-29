using Poker.Application.Authorization;
using Poker.Domain.Authorization;

namespace Poker.Application.Groups;

public sealed class GroupService(IGroupStore store) : IGroupService
{
    public Task<IReadOnlyList<GroupSettings>> ListAsync(ActorIdentity actor, CancellationToken cancellationToken) =>
        store.ListAsync(actor, cancellationToken);

    public Task<GroupSettings?> GetAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken) =>
        store.GetAsync(actor, groupId, cancellationToken);

    public Task<GroupResult<GroupSettings>> CreateAsync(ActorIdentity actor, GroupSettingsInput input, string correlationId, CancellationToken cancellationToken) =>
        Validate(input) is { Count: > 0 } errors
            ? Task.FromResult(new GroupResult<GroupSettings>(GroupCommandStatus.Invalid, Errors: errors))
            : store.CreateAsync(actor, input, correlationId, cancellationToken);

    public Task<GroupResult<GroupSettings>> UpdateAsync(ActorIdentity actor, Guid groupId, GroupSettingsInput input, string correlationId, CancellationToken cancellationToken) =>
        ValidateUpdate(input) is { Count: > 0 } errors
            ? Task.FromResult(new GroupResult<GroupSettings>(GroupCommandStatus.Invalid, Errors: errors))
            : store.UpdateAsync(actor, groupId, input, correlationId, cancellationToken);

    public Task<GroupResult<IReadOnlyList<GroupProfile>>> ListProfilesAsync(ActorIdentity actor, Guid groupId, CancellationToken cancellationToken) =>
        store.ListProfilesAsync(actor, groupId, cancellationToken);

    public Task<GroupResult<GroupProfile>> SaveProfileAsync(ActorIdentity actor, Guid groupId, Guid? profileId, string? displayName, long? expectedVersion, string correlationId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Trim().Length > 100)
        {
            return Task.FromResult(new GroupResult<GroupProfile>(
                GroupCommandStatus.Invalid,
                Errors: new Dictionary<string, string[]> { ["displayName"] = ["Enter a display name of 1 to 100 characters."] }));
        }

        if (profileId is not null && expectedVersion is not > 0)
        {
            return Task.FromResult(new GroupResult<GroupProfile>(
                GroupCommandStatus.Invalid,
                Errors: new Dictionary<string, string[]> { ["expectedVersion"] = ["The current profile version is required."] }));
        }

        return store.SaveProfileAsync(actor, groupId, profileId, displayName.Trim(), expectedVersion, correlationId, cancellationToken);
    }

    private static Dictionary<string, string[]> ValidateUpdate(GroupSettingsInput input)
    {
        var errors = Validate(input);
        if (input.ExpectedVersion is not > 0)
            errors["expectedVersion"] = ["The current settings version is required."];
        return errors;
    }

    private static Dictionary<string, string[]> Validate(GroupSettingsInput input)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 100)
            errors["name"] = ["Enter a group name of 1 to 100 characters."];
        if (input.CurrencyCode is not ("USD" or "INR"))
            errors["currencyCode"] = ["Select USD or INR."];
        if (string.IsNullOrWhiteSpace(input.TimeZoneId) || input.TimeZoneId.Length > 64
            || !TimeZoneInfo.TryFindSystemTimeZoneById(input.TimeZoneId, out _))
            errors["timeZoneId"] = ["Select a valid time zone."];
        if (input.DefaultBuyInAmount is not decimal amount || amount < 0.01m || amount > 100000m
            || ((decimal.GetBits(amount)[3] >> 16) & 0xff) > 2)
            errors["defaultBuyInAmount"] = ["Enter an amount from 0.01 to 100000 with at most two decimal places."];
        if (input.DefaultPointsPerBuyIn is not long points || points <= 0 || points > 1000000 || points % 2 != 0)
            errors["defaultPointsPerBuyIn"] = ["Enter a positive even number no greater than 1000000."];
        if (input.PlayerEntryMode != PlayerEntryMode.OrganizerOnly)
            errors["playerEntryMode"] = ["Player game entries are not supported; use OrganizerOnly."];
        return errors;
    }
}
