using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Poker.Application.Authorization;
using Poker.Infrastructure.Persistence;

namespace Poker.Api.Invitations;

public sealed class LocalInvitationMailbox(
    IServiceScopeFactory scopes,
    IInvitationProtection protection,
    TimeProvider clock,
    ILogger<LocalInvitationMailbox> logger) : BackgroundService
{
    public static string DirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PokerAi", "invitation-mailbox");

    public string CaptureDirectory { get; init; } = DirectoryPath;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CaptureBatchAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                or CryptographicException or Npgsql.NpgsqlException)
            {
                logger.LogError("Local invitation capture failed ({FailureType}); queued mail is not delivered and will be retried.",
                    exception.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    public async Task<int> CaptureBatchAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        var messages = await db.InvitationEmails.FromSqlInterpolated(
            $"SELECT * FROM invitation_emails WHERE \"CapturedAt\" IS NULL AND \"NextAttemptAt\" <= {now} ORDER BY \"CreatedAt\" LIMIT 20 FOR UPDATE SKIP LOCKED")
            .ToArrayAsync(ct);
        foreach (var message in messages)
        {
            try
            {
                Directory.CreateDirectory(CaptureDirectory);
                var path = Path.Combine(CaptureDirectory, $"{message.Id:N}.json");
                var payload = protection.Unprotect(message.ProtectedMessage);
                await File.WriteAllTextAsync(path, payload, ct);
                message.CapturedAt = now;
                message.ProtectedMessage = "";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
            {
                message.Attempts++;
                message.NextAttemptAt = now.AddMinutes(Math.Min(message.Attempts, 60));
                logger.LogError("Local invitation message {MessageId} was not captured ({FailureType}); it remains queued.",
                    message.Id, exception.GetType().Name);
            }
        }
        var claims = await db.ProfileClaims.FromSqlInterpolated(
            $"SELECT * FROM profile_claims WHERE \"ProtectedMessage\" IS NOT NULL ORDER BY \"CreatedAt\" LIMIT 20 FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);
        foreach (var claim in claims)
        {
            if (claim.ExpiresAt > now && claim.State == "Challenge")
            {
                Directory.CreateDirectory(CaptureDirectory);
                var path = Path.Combine(CaptureDirectory, $"{claim.Id:N}.json");
                await File.WriteAllTextAsync(path, protection.Unprotect(claim.ProtectedMessage!), ct);
            }
            claim.ProtectedMessage = null;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return messages.Length + claims.Count;
    }
}
