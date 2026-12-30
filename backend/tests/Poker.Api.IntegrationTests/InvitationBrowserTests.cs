using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Poker.Api.Invitations;
using Poker.Application.Authorization;

namespace Poker.Api.IntegrationTests;

public sealed partial class FinancialCommandEndToEndTests
{
    private sealed class BrowserFactAttribute : FactAttribute
    {
        public BrowserFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("POKER_INVITATION_BROWSER") != "1")
                Skip = "Set POKER_INVITATION_BROWSER=1 with web dependencies and Chromium installed.";
        }
    }

    [BrowserFact]
    public async Task InvitationBrowserSeparatesMembershipAndHistory()
    {
        await AddExpenseParticipantAsync();
        var mailbox = Directory.CreateTempSubdirectory("poker-auth03-");
        try
        {
            await using var factory = _factory!.WithWebHostBuilder(builder => builder.UseUrls("http://127.0.0.1:0").ConfigureTestServices(services =>
            {
                services.AddSingleton(new LocalInvitationOptions(true));
                services.AddHostedService(provider => new LocalInvitationMailbox(
                    provider.GetRequiredService<IServiceScopeFactory>(),
                    provider.GetRequiredService<IInvitationProtection>(),
                    TimeProvider.System, NullLogger<LocalInvitationMailbox>.Instance)
                { CaptureDirectory = mailbox.FullName });
            }));
            factory.UseKestrel(0);
            var addresses = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
            var web = Path.GetFullPath("../../../../../../web", AppContext.BaseDirectory);
            using var runner = Process.Start(new ProcessStartInfo("node", "scripts/auth-03-browser.mjs")
            {
                WorkingDirectory = web,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardError = true,
            })!;
            var errors = runner.StandardError.ReadToEndAsync();
            try
            {
                await runner.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
                {
                    api = addresses.Addresses.Single(),
                    mailbox = mailbox.FullName,
                    owner = CreateToken(),
                    applicant = CreateToken("auth03-browser-applicant"),
                    group = _groupId,
                    game = _gameId,
                    participantId = _participantId,
                }));
                runner.StandardInput.Close();
                await runner.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(2));
                var diagnostics = await errors;
                Assert.True(runner.ExitCode == 0, diagnostics);
            }
            finally
            {
                if (!runner.HasExited) runner.Kill(entireProcessTree: true);
            }
        }
        finally
        {
            mailbox.Delete(recursive: true);
        }
    }
}
