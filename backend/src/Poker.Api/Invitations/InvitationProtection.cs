using Microsoft.AspNetCore.DataProtection;
using Poker.Application.Authorization;

namespace Poker.Api.Invitations;

public sealed class InvitationProtection(IDataProtectionProvider provider) : IInvitationProtection
{
    private readonly IDataProtector _protector = provider.CreateProtector("PokerAi.LocalInvitations.v1");
    public string Protect(string value) => _protector.Protect(value);
    public string Unprotect(string value) => _protector.Unprotect(value);
}
