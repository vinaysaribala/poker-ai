using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Poker.Api.Realtime;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed partial class FinancialCommandEndToEndTests : IAsyncLifetime
{
    private const string Issuer = "https://issuer.txn01.synthetic.invalid";
    private const string Audience = "poker-api";
    private const string OwnerSubject = "txn01-owner";
    private const string TestPath = "/test-only/txn01/financial-command";
    private static readonly SymmetricSecurityKey SigningKey = new(
        Encoding.UTF8.GetBytes("synthetic-txn01-signing-key-for-integration-only"));
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly string _databaseName = $"poker_ai_txn01_e2e_{Guid.NewGuid():N}";
    private readonly TestControl _control = new();
    private string _adminConnectionString = "";
    private string _testConnectionString = "";
    private WebApplicationFactory<Program>? _factory;
    private Guid _ownerId;
    private Guid _groupId;
    private Guid _gameId;
    private Guid _participantId;

    public async Task InitializeAsync()
    {
        _adminConnectionString =
            Environment.GetEnvironmentVariable("POKER_TEST_DATABASE")
            ?? "Host=127.0.0.1;Port=5432;Database=poker_ai;Username=poker_ai;Password=poker_ai_local_only";

        await using var admin = new NpgsqlConnection(_adminConnectionString);
        await admin.OpenAsync();
        await using (var command = admin.CreateCommand())
        {
            command.CommandText = $"CREATE DATABASE \"{_databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }

        _testConnectionString = new NpgsqlConnectionStringBuilder(_adminConnectionString)
        {
            Database = _databaseName,
        }.ConnectionString;

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:PokerDatabase"] = _testConnectionString,
                    ["Authentication:Issuer"] = Issuer,
                    ["Authentication:Audience"] = Audience,
                }));
            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>(
                    JwtBearerDefaults.AuthenticationScheme,
                    options =>
                    {
                        options.TokenValidationParameters = new TokenValidationParameters
                        {
                            ValidateIssuer = true,
                            ValidIssuer = Issuer,
                            ValidateAudience = true,
                            ValidAudience = Audience,
                            ValidateLifetime = true,
                            ValidateIssuerSigningKey = true,
                            IssuerSigningKey = SigningKey,
                            ClockSkew = TimeSpan.Zero,
                        };
                    });
                var dispatcher = services.Single(descriptor =>
                    descriptor.ServiceType == typeof(IHostedService)
                    && descriptor.ImplementationType == typeof(RealtimeOutboxDispatcher));
                services.Remove(dispatcher);
                services.AddSingleton<RealtimeOutboxDispatcher>();
                services.AddSingleton<IStartupFilter>(new TestCommandStartupFilter(_control));
            });
        });
        _factory.UseKestrel(0);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await db.Database.MigrateAsync();

        var owner = new UserAccountEntity
        {
            Id = Guid.NewGuid(),
            Issuer = Issuer,
            Subject = OwnerSubject,
        };
        var group = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "TXN-01 synthetic group",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        var game = new GameEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            State = GameState.Active,
            BuyInAmount = 10m,
            PointsPerBuyIn = 200,
            StartedAt = DateTimeOffset.UtcNow,
        };
        var profile = new ProfileEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = owner.Id,
            DisplayName = "TXN-01 synthetic participant",
            Version = 1,
        };
        var participant = new GameParticipantEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            GameId = game.Id,
            ProfileId = profile.Id,
            JoinOrder = 1,
            IsHost = true,
        };
        _ownerId = owner.Id;
        _groupId = group.Id;
        _gameId = game.Id;
        _participantId = participant.Id;
        db.AddRange(owner, group, game, profile, participant, new MembershipEntity
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            AccountId = owner.Id,
            Role = GroupRole.Owner,
        });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        _control.AbortResponse.TrySetResult();
        _control.ResumeRequest.TrySetResult();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (string.IsNullOrEmpty(_adminConnectionString))
        {
            return;
        }

        await using var admin = new NpgsqlConnection(_adminConnectionString);
        await admin.OpenAsync();
        await using (var command = admin.CreateCommand())
        {
            command.CommandText =
                $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity "
                + $"WHERE datname = '{_databaseName}' AND pid <> pg_backend_pid();";
            await command.ExecuteNonQueryAsync();
        }
        await using (var command = admin.CreateCommand())
        {
            command.CommandText = $"DROP DATABASE IF EXISTS \"{_databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task LostHttpResponseRetryReturnsStoredResultAndOneDeliveredLogicalEvent()
    {
        Assert.NotNull(_factory);
        await AssertTestRouteAbsentFromProductionHostAsync();
        using var client = _factory.CreateClient();
        var token = CreateToken();
        await using var realtime = new HubConnectionBuilder()
            .WithUrl(new Uri(client.BaseAddress!, "/hubs/realtime"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
        var changes = new ConcurrentQueue<RealtimeResourceChanged>();
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        realtime.On<RealtimeResourceChanged>("GameChanged", change =>
        {
            changes.Enqueue(change);
            received.TrySetResult();
        });
        await realtime.StartAsync();
        Assert.True(await realtime.InvokeAsync<bool>("SubscribeGroup", _groupId));
        Assert.True(await realtime.InvokeAsync<bool>("SubscribeGame", _groupId, _gameId));

        var request = new SyntheticRequest(_groupId, _gameId, _participantId, 1, 100m);
        var key = $"txn01-{Guid.NewGuid():N}";
        await using var observationScope = _factory.Services.CreateAsyncScope();
        var observationDb = observationScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await observationDb.Database.OpenConnectionAsync();
        using var firstRequest = CreateRequest(token, key, request);
        var firstResponse = client.SendAsync(firstRequest);
        var dispatcher = _factory.Services.GetRequiredService<RealtimeOutboxDispatcher>();
        var dispatcherStarted = false;
        try
        {
            await _control.Committed.Task.WaitAsync(Timeout);
            Assert.False(firstResponse.IsCompleted);

            var beforeRetry = await ReadSnapshotAsync(observationDb, key);
            Assert.Equal(1, beforeRetry.Commands);
            Assert.Equal(1, beforeRetry.Entries);
            Assert.Equal(1, beforeRetry.Audits);
            Assert.Equal(1, beforeRetry.OutboxEvents);
            Assert.Equal(2, beforeRetry.GameVersion);
            Assert.Equal(1, beforeRetry.GroupVersion);
            Assert.Equal(2, beforeRetry.Event.ResourceVersion);
            Assert.Equal(1, beforeRetry.Event.GroupVersion);
            Assert.Equal("game", beforeRetry.Event.ResourceType);
            Assert.Equal(_gameId, beforeRetry.Event.ResourceId);
            Assert.Equal(_groupId, beforeRetry.Event.GroupId);
            Assert.Equal(beforeRetry.EntryId, beforeRetry.Result.EntryId);
            Assert.Equal(2, beforeRetry.Result.Version);
            Assert.Equal(1, _control.ApplyCount);

            _control.AbortResponse.TrySetResult();
            await Assert.ThrowsAsync<HttpRequestException>(
                async () => await firstResponse.WaitAsync(Timeout));

            using var retry = CreateRequest(token, key, request);
            using var response = await client.SendAsync(retry);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var replay = await response.Content.ReadFromJsonAsync<SyntheticResult>();
            Assert.Equal(beforeRetry.Result, replay);

            var afterRetry = await ReadSnapshotAsync(observationDb, key);
            Assert.Equal(beforeRetry, afterRetry);
            Assert.Equal(1, _control.ApplyCount);

            await dispatcher.StartAsync(CancellationToken.None);
            dispatcherStarted = true;
            await received.Task.WaitAsync(Timeout);
            await WaitForOutboxToDrainAsync();
            var delivered = Assert.Single(changes.Select(change => change.EventId).Distinct());
            Assert.Equal(beforeRetry.Event.Id, delivered);
            Assert.All(changes, change =>
            {
                Assert.Equal(_groupId, change.GroupId);
                Assert.Equal(_gameId, change.ResourceId);
                Assert.Equal("game", change.ResourceType);
                Assert.Equal(1, change.GroupVersion);
                Assert.Equal(2, change.ResourceVersion);
            });
        }
        finally
        {
            _control.AbortResponse.TrySetResult();
            if (dispatcherStarted)
            {
                await dispatcher.StopAsync(CancellationToken.None);
            }
        }
    }

    private async Task AssertTestRouteAbsentFromProductionHostAsync()
    {
        await using var standardFactory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:PokerDatabase"] = _testConnectionString,
                        ["Authentication:Authority"] = null,
                        ["Authentication:Issuer"] = Issuer,
                        ["Authentication:Audience"] = Audience,
                    }));
            });
        using var client = standardFactory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            TestPath, new SyntheticRequest(_groupId, _gameId, _participantId, 1, 100m));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<Snapshot> ReadSnapshotAsync(PokerDbContext db, string key)
    {
        var commands = await db.FinancialCommands.AsNoTracking().ToArrayAsync();
        var entries = await db.FinancialEntries.AsNoTracking().ToArrayAsync();
        var audits = await db.AuditEvents.AsNoTracking().ToArrayAsync();
        var events = await db.RealtimeOutbox.AsNoTracking().ToArrayAsync();
        var command = Assert.Single(commands);
        var entry = Assert.Single(entries);
        var audit = Assert.Single(audits);
        var item = Assert.Single(events);
        var result = JsonSerializer.Deserialize<SyntheticResult>(command.ResultJson);
        Assert.NotNull(result);
        Assert.Equal(_groupId, command.GroupId);
        Assert.Equal(_gameId, command.GameId);
        Assert.Equal(_ownerId, command.ActorAccountId);
        Assert.Equal(key, command.IdempotencyKey);
        Assert.Equal(2, command.ResultVersion);
        Assert.Equal(command.Id, entry.FinancialCommandId);
        Assert.Equal(_gameId, entry.GameId);
        Assert.Equal(_participantId, entry.ParticipantId);
        Assert.Equal(_ownerId, entry.ActorAccountId);
        Assert.Equal(FinancialEntryType.BuyIn, entry.EntryType);
        Assert.Equal(100m, entry.MinorUnitAmount);
        Assert.Equal(key, entry.IdempotencyKey);
        Assert.Equal(_groupId, audit.TargetGroupId);
        Assert.Equal(_ownerId, audit.ActorAccountId);
        Assert.Equal("txn01-synthetic-buy-in", audit.Operation);
        Assert.Equal(2, audit.ResourceVersion);
        return new Snapshot(
            commands.Length,
            entries.Length,
            audits.Length,
            events.Length,
            await db.Games.Where(game => game.Id == _gameId).Select(game => game.RowVersion).SingleAsync(),
            await db.Groups.Where(group => group.Id == _groupId).Select(group => group.RealtimeVersion).SingleAsync(),
            command.Id,
            entry.Id,
            audit.Id,
            result,
            new EventSnapshot(
                item.Id, item.GroupId, item.ResourceId, item.ResourceType,
                item.GroupVersion, item.ResourceVersion));
    }

    private async Task WaitForOutboxToDrainAsync()
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (true)
        {
            await using var scope = _factory!.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            if (!await db.RealtimeOutbox.AnyAsync(timeout.Token))
            {
                return;
            }
            await Task.Delay(25, timeout.Token);
        }
    }

    private static HttpRequestMessage CreateRequest(string token, string key, SyntheticRequest request)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, TestPath)
        {
            Content = JsonContent.Create(request),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }

    private static string CreateToken(string subject = OwnerSubject)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            Issuer,
            Audience,
            [new Claim("sub", subject)],
            now.AddMinutes(-1),
            now.AddMinutes(5),
            new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class TestCommandStartupFilter(TestControl control) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                if (context.Request.Headers.ContainsKey("X-Test-Pause-Before-Command"))
                {
                    control.RequestPaused.TrySetResult();
                    await control.ResumeRequest.Task.WaitAsync(context.RequestAborted);
                }
                // Buffer one product response in the test host so no bytes reach the client.
                if (context.Request.Headers.ContainsKey("X-Test-Lose-Response"))
                {
                    await using var buffer = new MemoryStream();
                    context.Response.Body = buffer;
                    await nextMiddleware(context);
                    control.Committed.TrySetResult();
                    await control.AbortResponse.Task.WaitAsync(context.RequestAborted);
                    context.Abort();
                    return;
                }
                if (context.Request.Path != TestPath || !HttpMethods.IsPost(context.Request.Method))
                {
                    await nextMiddleware(context);
                    return;
                }

                var authentication = await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
                var actor = authentication.Principal is null
                    ? null
                    : ActorIdentityResolver.Resolve(authentication.Principal);
                if (!authentication.Succeeded || actor is null)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }

                var request = await context.Request.ReadFromJsonAsync<SyntheticRequest>();
                if (request is null || !context.Request.Headers.TryGetValue("Idempotency-Key", out var key))
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }

                var db = context.RequestServices.GetRequiredService<PokerDbContext>();
                var executor = context.RequestServices.GetRequiredService<IFinancialCommandTransaction>();
                var result = await executor.ExecuteAsync(
                    new FinancialCommandScope(
                        actor,
                        request.GroupId,
                        request.GameId,
                        GroupOperation.RecordBuyInsAndReturns,
                        "txn01-synthetic-buy-in",
                        key.ToString(),
                        request.ExpectedVersion,
                        "txn01-synthetic-correlation"),
                    request,
                    (_, cancellationToken) => db.GameParticipants.AsNoTracking().AnyAsync(
                        participant => participant.Id == request.ParticipantId
                            && participant.GameId == request.GameId
                            && participant.GroupId == request.GroupId,
                        cancellationToken),
                    (accountId, version, _) =>
                    {
                        Interlocked.Increment(ref control.ApplyCount);
                        var entry = new FinancialEntryEntity
                        {
                            Id = Guid.NewGuid(),
                            GameId = request.GameId,
                            ParticipantId = request.ParticipantId,
                            EntryType = FinancialEntryType.BuyIn,
                            MinorUnitAmount = request.Amount,
                            PointQuantity = 200,
                            ActorAccountId = accountId,
                            CorrelationId = "txn01-synthetic-entry",
                            RecordedAt = DateTimeOffset.UtcNow,
                        };
                        db.FinancialEntries.Add(entry);
                        return Task.FromResult(new SyntheticResult(entry.Id, version));
                    },
                    context.RequestAborted);

                if (result.Status != FinancialCommandStatus.Succeeded || result.Value is null)
                {
                    throw new InvalidOperationException($"Synthetic command failed: {result.Status}.");
                }

                if (Interlocked.Increment(ref control.Responses) == 1)
                {
                    control.Committed.TrySetResult();
                    await control.AbortResponse.Task.WaitAsync(context.RequestAborted);
                    context.Abort();
                    return;
                }

                await context.Response.WriteAsJsonAsync(result.Value, context.RequestAborted);
            });
            next(app);
        };
    }

    private sealed class TestControl
    {
        public readonly TaskCompletionSource Committed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource AbortResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource RequestPaused = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource ResumeRequest = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int ApplyCount;
        public int Responses;
    }

    private sealed record SyntheticRequest(
        Guid GroupId,
        Guid GameId,
        Guid ParticipantId,
        long ExpectedVersion,
        decimal Amount);

    private sealed record SyntheticResult(Guid EntryId, long Version);

    private sealed record EventSnapshot(
        Guid Id,
        Guid GroupId,
        Guid? ResourceId,
        string ResourceType,
        long GroupVersion,
        long ResourceVersion);

    private sealed record Snapshot(
        int Commands,
        int Entries,
        int Audits,
        int OutboxEvents,
        long GameVersion,
        long GroupVersion,
        Guid CommandId,
        Guid EntryId,
        Guid AuditId,
        SyntheticResult Result,
        EventSnapshot Event);
}
