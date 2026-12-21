using System.Security.Claims;

namespace Poker.Application.Authorization;

public static class ActorIdentityResolver
{
    public static ActorIdentity? Resolve(ClaimsPrincipal principal)
    {
        var authenticatedIdentities = principal.Identities
            .Where(identity => identity.IsAuthenticated)
            .ToArray();
        if (authenticatedIdentities.Length != 1)
        {
            return null;
        }

        var claims = authenticatedIdentities[0].Claims;
        var issuers = claims
            .Where(claim => claim.Type == "iss")
            .Select(claim => claim.Value)
            .ToArray();
        var subjects = claims
            .Where(claim => claim.Type == "sub")
            .Select(claim => claim.Value)
            .ToArray();
        if (issuers.Length != 1
            || subjects.Length != 1
            || string.IsNullOrWhiteSpace(issuers[0])
            || string.IsNullOrWhiteSpace(subjects[0])
            || issuers[0].Length > 512
            || subjects[0].Length > 512)
        {
            return null;
        }

        return new ActorIdentity(issuers[0], subjects[0]);
    }
}
