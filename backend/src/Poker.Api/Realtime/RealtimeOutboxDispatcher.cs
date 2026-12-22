using Microsoft.EntityFrameworkCore;
using Poker.Infrastructure.Persistence;

namespace Poker.Api.Realtime;

public sealed class RealtimeOutboxDispatcher(
    IServiceScopeFactory scopeFactory,
    IRealtimeSubscriptionCoordinator coordinator,
    ILogger<RealtimeOutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var dispatched = await DispatchBatchAsync(stoppingToken);
                if (dispatched == 0)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(250), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Realtime outbox dispatch failed; pending messages will be retried.");
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
        }
    }

    private async Task<int> DispatchBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var pending = await db.RealtimeOutbox
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Take(50)
            .ToArrayAsync(cancellationToken);

        foreach (var item in pending)
        {
            await coordinator.PublishAsync(
                new RealtimeResourceChanged(
                    item.Id,
                    item.GroupId,
                    item.ResourceType,
                    item.ResourceId,
                    item.GroupVersion,
                    item.ResourceVersion),
                cancellationToken);
            db.RealtimeOutbox.Remove(item);
            await db.SaveChangesAsync(cancellationToken);
        }

        return pending.Length;
    }
}
