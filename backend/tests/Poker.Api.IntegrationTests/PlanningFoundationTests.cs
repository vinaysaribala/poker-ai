using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Poker.Application.Financial;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed partial class FinancialCommandEndToEndTests
{
    [Fact]
    public async Task PlanningFoundationUpgradePreservesUnclassifiedExistingReturn()
    {
        using var client = BuyInClient();
        using var request = ReturnMessage("foundation-legacy-return",
            new ReturnRequest(_participantId, 350, null, 1, "Other"));
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await db.FinancialEntries.ExecuteUpdateAsync(
            setters => setters.SetProperty(item => item.ReturnPurpose, (ReturnPurpose?)null));
        await db.Database.MigrateAsync("20261225142046_Exp01ExpenseRecording");
        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();

        var participant = await db.GameParticipants.AsNoTracking().SingleAsync();
        var entry = await db.FinancialEntries.AsNoTracking().SingleAsync();
        Assert.Equal(ParticipantLifecycleState.Unknown, participant.LifecycleState);
        Assert.Null(entry.ReturnPurpose);
        Assert.Equal(350, entry.PointQuantity);
        Assert.Equal(FinancialEntryType.Return, entry.EntryType);
        Assert.Equal(2, await db.Games.Select(game => game.RowVersion).SingleAsync());
    }

    [Fact]
    public async Task PlanningFoundationRejectsDuplicateAndInvalidReversalLinks()
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var original = FoundationEntry(FinancialEntryType.Return, "foundation-original");
        var reversal = FoundationEntry(FinancialEntryType.Reversal, "foundation-reversal");
        var another = FoundationEntry(FinancialEntryType.Reversal, "foundation-another");
        var adjustment = FoundationEntry(FinancialEntryType.Adjustment, "foundation-adjustment");
        var otherAdjustment = FoundationEntry(FinancialEntryType.Adjustment, "foundation-other-adjustment");
        db.FinancialEntries.AddRange(original, reversal, another, adjustment, otherAdjustment);
        await db.SaveChangesAsync();

        db.FinancialReversals.Add(new FinancialReversalEntity
        {
            GameId = _gameId,
            ParticipantId = _participantId,
            OriginalEntryId = original.Id,
            OriginalEntryType = FinancialEntryType.Return,
            ReversalEntryId = reversal.Id,
            Reason = "Synthetic correction",
        });
        await db.SaveChangesAsync();
        db.ReturnAdjustmentLinks.Add(new ReturnAdjustmentLinkEntity
        {
            GameId = _gameId,
            ReturnEntryId = original.Id,
            AdjustmentEntryId = adjustment.Id,
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        db.FinancialReversals.Add(new FinancialReversalEntity
        {
            GameId = _gameId,
            ParticipantId = _participantId,
            OriginalEntryId = original.Id,
            OriginalEntryType = FinancialEntryType.Return,
            ReversalEntryId = another.Id,
            Reason = "Synthetic duplicate",
        });
        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(duplicate.InnerException).SqlState);
        db.ChangeTracker.Clear();

        db.ReturnAdjustmentLinks.Add(new ReturnAdjustmentLinkEntity
        {
            GameId = _gameId,
            ReturnEntryId = original.Id,
            AdjustmentEntryId = another.Id,
        });
        var wrongType = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(wrongType.InnerException).SqlState);
        db.ChangeTracker.Clear();

        db.ReturnAdjustmentLinks.Add(new ReturnAdjustmentLinkEntity
        {
            GameId = Guid.NewGuid(),
            ReturnEntryId = original.Id,
            AdjustmentEntryId = otherAdjustment.Id,
        });
        var crossGame = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(crossGame.InnerException).SqlState);
        db.ChangeTracker.Clear();
        Assert.Single(await db.FinancialReversals.AsNoTracking().ToArrayAsync());
        Assert.Single(await db.ReturnAdjustmentLinks.AsNoTracking().ToArrayAsync());
    }

    [Fact]
    public async Task PlanningFoundationPreservesSettlementHistoryOnDowngrade()
    {
        var other = await AddExpenseParticipantAsync();
        await using var scope = _factory!.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var proposal = new SettlementProposalEntity
        {
            Id = Guid.NewGuid(),
            GameId = _gameId,
            SourceGameVersion = 1,
        };
        var instruction = new SettlementInstructionEntity
        {
            Id = Guid.NewGuid(),
            ProposalId = proposal.Id,
            GameId = _gameId,
            PayerParticipantId = _participantId,
            RecipientParticipantId = other,
        };
        db.SettlementProposals.Add(proposal);
        db.SettlementInstructions.Add(instruction);
        db.SettlementAllocations.Add(new SettlementAllocationEntity
        {
            Id = Guid.NewGuid(),
            InstructionId = instruction.Id,
            GameId = _gameId,
            MinorUnitAmount = 100,
            Origin = SettlementAllocationOrigin.Custom,
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        db.SettlementInstructions.Add(new SettlementInstructionEntity
        {
            Id = Guid.NewGuid(),
            ProposalId = proposal.Id,
            GameId = _gameId,
            PayerParticipantId = _participantId,
            RecipientParticipantId = _participantId,
        });
        var invalid = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(invalid.InnerException).SqlState);
        db.ChangeTracker.Clear();

        var downgrade = await Assert.ThrowsAnyAsync<Exception>(
            () => db.Database.MigrateAsync("20261225142046_Exp01ExpenseRecording"));
        Assert.True(downgrade is PostgresException || downgrade.InnerException is PostgresException);
        Assert.Single(await db.SettlementAllocations.AsNoTracking().ToArrayAsync());
    }

    private FinancialEntryEntity FoundationEntry(FinancialEntryType type, string key) => new()
    {
        Id = Guid.NewGuid(),
        GameId = _gameId,
        ParticipantId = _participantId,
        ActorAccountId = _ownerId,
        EntryType = type,
        IdempotencyKey = key,
        CorrelationId = "synthetic-foundation",
        RecordedAt = DateTimeOffset.UtcNow,
    };
}
