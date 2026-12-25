using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Poker.Application.Authorization;
using Poker.Application.Games;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed class RealtimeApiTests : IAsyncLifetime
{
    private const string Issuer = "https://issuer.real01.synthetic.invalid";
    private const string Audience = "poker-api";
    private const string OwnerSubject = "real01-owner";
    private const string PlayerSubject = "real01-player";
    private const string ForeignSubject = "real01-foreign";
    private static readonly SymmetricSecurityKey SigningKey = new(
        Encoding.UTF8.GetBytes("synthetic-real01-signing-key-for-integration-only"));

    private readonly string _databaseName = $"poker_ai_real01_{Guid.NewGuid():N}";
    private string _adminConnectionString = "";
    private string _testConnectionString = "";
    private WebApplicationFactory<Program>? _factory;
    private Guid _groupId;
    private Guid _foreignGroupId;
    private Guid _playerAccountId;
    private Guid _gameId;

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

        var connectionBuilder = new NpgsqlConnectionStringBuilder(_adminConnectionString)
        {
            Database = _databaseName,
        };
        _testConnectionString = connectionBuilder.ConnectionString;

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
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
            });
        });

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await db.Database.MigrateAsync();

        var owner = CreateAccount(OwnerSubject);
        var player = CreateAccount(PlayerSubject);
        var foreign = CreateAccount(ForeignSubject);
        var group = CreateGroup("REAL-01 synthetic");
        var foreignGroup = CreateGroup("REAL-01 foreign synthetic");
        _groupId = group.Id;
        _foreignGroupId = foreignGroup.Id;
        _playerAccountId = player.Id;
        _gameId = Guid.NewGuid();
        db.AddRange(
            owner,
            player,
            foreign,
            group,
            foreignGroup,
            CreateMembership(group.Id, owner.Id, GroupRole.Owner),
            CreateMembership(group.Id, player.Id, GroupRole.Player),
            CreateMembership(foreignGroup.Id, foreign.Id, GroupRole.Owner),
            new GameEntity
            {
                Id = _gameId,
                GroupId = group.Id,
                CurrencyCode = "USD",
                TimeZoneId = "UTC",
                State = GameState.Active,
                BuyInAmount = 10m,
                PointsPerBuyIn = 200,
                StartedAt = DateTimeOffset.UtcNow,
            });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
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
    public async Task GroupSubscriptionsDeliverChangesAndRevokeLiveAndReconnectAccess()
    {
        Assert.NotNull(_factory);
        using var ownerClient = _factory.CreateClient();
        await using var ownerRealtime = CreateHubConnection(OwnerSubject);
        await using var player = CreateHubConnection(PlayerSubject);
        var playerChanges = new ConcurrentQueue<Guid>();
        var gameChanges = new ConcurrentQueue<Guid>();
        var gameVersions = new ConcurrentQueue<long>();
        var ownerGameVersions = new ConcurrentQueue<long>();
        var accessChanges = new ConcurrentQueue<Guid>();
        ownerRealtime.On<RealtimeGamePayload>("GameChanged", change =>
            ownerGameVersions.Enqueue(change.ResourceVersion));
        player.On<RealtimeChangePayload>("GroupChanged", change =>
            playerChanges.Enqueue(change.GroupId));
        player.On<RealtimeGamePayload>("GameChanged", change =>
        {
            if (change.ResourceId is Guid gameId)
            {
                gameChanges.Enqueue(gameId);
                gameVersions.Enqueue(change.ResourceVersion);
            }
        });
        player.On<RealtimeRevocationPayload>("AccessChanged", change =>
            accessChanges.Enqueue(change.GroupId));

        await ownerRealtime.StartAsync();
        Assert.True(await ownerRealtime.InvokeAsync<bool>("SubscribeGroup", _groupId));
        Assert.True(await ownerRealtime.InvokeAsync<bool>("SubscribeGame", _groupId, _gameId));
        await player.StartAsync();
        Assert.True(await player.InvokeAsync<bool>("SubscribeGroup", _groupId));
        Assert.False(await player.InvokeAsync<bool>("SubscribeGame", _groupId, _gameId));
        await using (var scope = _factory!.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var profile = new ProfileEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = _playerAccountId,
                DisplayName = "Synthetic participant",
                Version = 1,
            };
            db.AddRange(profile, new GameParticipantEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                GameId = _gameId,
                ProfileId = profile.Id,
                JoinOrder = 1,
            });
            await db.SaveChangesAsync();
        }
        Assert.True(await player.InvokeAsync<bool>("SubscribeGame", _groupId, _gameId));

        await using var foreign = CreateHubConnection(ForeignSubject);
        await foreign.StartAsync();
        Assert.False(await foreign.InvokeAsync<bool>("SubscribeGroup", _groupId));
        Assert.False(await foreign.InvokeAsync<bool>("SubscribeGame", _groupId, _gameId));
        Assert.True(await foreign.InvokeAsync<bool>("SubscribeGroup", _foreignGroupId));

        using (var update = UpdateGroupRequest(OwnerSubject, _groupId, "First update", 1))
        {
            Assert.Equal(HttpStatusCode.OK, (await ownerClient.SendAsync(update)).StatusCode);
        }

        await WaitUntilAsync(() => playerChanges.Contains(_groupId));
        Assert.Contains(_groupId, playerChanges);
        await TransitionGameAsync("archive", 1);
        await WaitUntilAsync(() => gameChanges.Contains(_gameId));
        Assert.Contains(_gameId, gameChanges);
        Assert.Contains(3, gameVersions);
        Assert.Contains(3, ownerGameVersions);

        using (var updateMember = UpdateMemberRequest(_groupId, _playerAccountId))
        {
            Assert.Equal(
                HttpStatusCode.NoContent,
                (await ownerClient.SendAsync(updateMember)).StatusCode);
        }

        await WaitUntilAsync(() => accessChanges.Count == 1);
        while (playerChanges.TryDequeue(out _))
        {
        }
        while (gameChanges.TryDequeue(out _))
        {
        }

        await TransitionGameAsync("restore", 3);
        await WaitForOutboxToDrainAsync();
        await Task.Delay(100);
        Assert.Empty(playerChanges);
        Assert.Empty(gameChanges);
        Assert.Contains(5, ownerGameVersions);
        Assert.DoesNotContain(5, gameVersions);

        using (var update = UpdateGroupRequest(OwnerSubject, _groupId, "After role change", 2))
        {
            Assert.Equal(HttpStatusCode.OK, (await ownerClient.SendAsync(update)).StatusCode);
        }

        await WaitForOutboxToDrainAsync();
        await Task.Delay(100);
        Assert.Empty(playerChanges);
        Assert.True(await player.InvokeAsync<bool>("SubscribeGroup", _groupId));
        Assert.True(await player.InvokeAsync<bool>("SubscribeGame", _groupId, _gameId));

        using (var revoke = AuthenticatedRequest(
            HttpMethod.Delete,
            $"/api/v1/groups/{_groupId}/members/{_playerAccountId}",
            OwnerSubject))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.SendAsync(revoke)).StatusCode);
        }

        await WaitUntilAsync(() => accessChanges.Count == 2);
        while (playerChanges.TryDequeue(out _))
        {
        }
        while (gameChanges.TryDequeue(out _))
        {
        }

        await TransitionGameAsync("archive", 5);
        using (var update = UpdateGroupRequest(OwnerSubject, _groupId, "After revocation", 3))
        {
            Assert.Equal(HttpStatusCode.OK, (await ownerClient.SendAsync(update)).StatusCode);
        }

        await WaitForOutboxToDrainAsync();
        await Task.Delay(100);
        Assert.Contains(7, ownerGameVersions);
        Assert.DoesNotContain(7, gameVersions);
        Assert.Empty(playerChanges);
        Assert.Empty(gameChanges);
        Assert.False(await player.InvokeAsync<bool>("SubscribeGroup", _groupId));

        await player.StopAsync();
        await using var reconnected = CreateHubConnection(PlayerSubject);
        await reconnected.StartAsync();
        Assert.False(await reconnected.InvokeAsync<bool>("SubscribeGroup", _groupId));
    }

    [Fact]
    public async Task ReconnectCanResynchronizeAndConcurrentUpdatesPublishOnlyCommittedState()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();
        await using var owner = CreateHubConnection(OwnerSubject);
        var delivered = new ConcurrentQueue<long>();
        void RecordChange(RealtimeChangePayload change)
        {
            if (change.GroupId == _groupId)
            {
                delivered.Enqueue(change.GroupVersion);
            }
        }

        owner.On<RealtimeChangePayload>("GroupChanged", RecordChange);

        await owner.StartAsync();
        Assert.True(await owner.InvokeAsync<bool>("SubscribeGroup", _groupId));
        await owner.StopAsync();

        using (var update = UpdateGroupRequest(OwnerSubject, _groupId, "Changed while offline", 1))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(update)).StatusCode);
        }

        await using var resumed = CreateHubConnection(OwnerSubject);
        resumed.On<RealtimeChangePayload>("GroupChanged", RecordChange);
        await resumed.StartAsync();
        Assert.True(await resumed.InvokeAsync<bool>("SubscribeGroup", _groupId));
        using (var settings = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{_groupId}",
            OwnerSubject))
        using (var response = await client.SendAsync(settings))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("Changed while offline", json.RootElement.GetProperty("name").GetString());
            Assert.Equal(2, json.RootElement.GetProperty("settingsVersion").GetInt64());
        }

        using var first = UpdateGroupRequest(OwnerSubject, _groupId, "Concurrent one", 2);
        using var second = UpdateGroupRequest(OwnerSubject, _groupId, "Concurrent two", 2);
        var results = await Task.WhenAll(client.SendAsync(first), client.SendAsync(second));
        Assert.Single(results, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, response => response.StatusCode == HttpStatusCode.Conflict);
        foreach (var response in results)
        {
            response.Dispose();
        }

        await WaitUntilAsync(() => delivered.Contains(2));
        Assert.Single(delivered, version => version == 2);
        await WaitForOutboxToDrainAsync();
    }

    [Fact]
    public async Task BrowserQueryTokensAreAcceptedOnlyByTheRealtimeHub()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();
        var token = Uri.EscapeDataString(CreateToken(OwnerSubject));

        using var negotiate = await client.PostAsync(
            $"/hubs/realtime/negotiate?negotiateVersion=1&access_token={token}",
            content: null);
        Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);

        using var apiRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/groups/?access_token={token}");
        using var apiResponse = await client.SendAsync(apiRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, apiResponse.StatusCode);
    }

    private HubConnection CreateHubConnection(string subject)
    {
        var token = CreateToken(subject);
        return new HubConnectionBuilder()
            .WithUrl(new Uri(_factory!.Server.BaseAddress, "/hubs/realtime"), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    var uri = new UriBuilder(context.Uri);
                    var query = uri.Query.TrimStart('?');
                    if (!query.Split('&', StringSplitOptions.RemoveEmptyEntries)
                        .Any(item => item.StartsWith("access_token=", StringComparison.Ordinal)))
                    {
                        var accessToken = $"access_token={Uri.EscapeDataString(token)}";
                        uri.Query = string.IsNullOrEmpty(query)
                            ? accessToken
                            : $"{query}&{accessToken}";
                    }
                    return await _factory.Server.CreateWebSocketClient()
                        .ConnectAsync(uri.Uri, cancellationToken);
                };
            })
            .Build();
    }

    private async Task WaitForOutboxToDrainAsync()
    {
        await WaitUntilAsync(async () =>
        {
            await using var scope = _factory!.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            return await db.RealtimeOutbox.CountAsync() == 0;
        });
    }

    private async Task TransitionGameAsync(string operation, long expectedVersion)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IGameStore>();
        var result = await store.TransitionAsync(
            new ActorIdentity(Issuer, OwnerSubject),
            _groupId,
            _gameId,
            operation,
            expectedVersion,
            Guid.NewGuid().ToString("N"),
            CancellationToken.None);
        Assert.Equal(GameCommandStatus.Succeeded, result.Status);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        await WaitUntilAsync(() => Task.FromResult(condition()));
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var timeout = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < timeout)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("The expected realtime condition was not reached.");
    }

    private static UserAccountEntity CreateAccount(string subject) =>
        new()
        {
            Id = Guid.NewGuid(),
            Issuer = Issuer,
            Subject = subject,
        };

    private static PokerGroupEntity CreateGroup(string name) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            CreatedAt = DateTimeOffset.UtcNow,
        };

    private static MembershipEntity CreateMembership(
        Guid groupId,
        Guid accountId,
        GroupRole role) =>
        new()
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            AccountId = accountId,
            Role = role,
        };

    private static HttpRequestMessage UpdateGroupRequest(
        string subject,
        Guid groupId,
        string name,
        long expectedVersion)
    {
        var request = AuthenticatedRequest(
            HttpMethod.Put,
            $"/api/v1/groups/{groupId}",
            subject);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new
            {
                name,
                currencyCode = "USD",
                timeZoneId = "UTC",
                defaultBuyInAmount = 10,
                defaultPointsPerBuyIn = 200,
                playerEntryMode = "OrganizerOnly",
                expectedVersion,
            }),
            Encoding.UTF8,
            "application/json");
        return request;
    }

    private static HttpRequestMessage UpdateMemberRequest(Guid groupId, Guid memberAccountId)
    {
        var request = AuthenticatedRequest(
            HttpMethod.Put,
            $"/api/v1/groups/{groupId}/members/{memberAccountId}",
            OwnerSubject);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new
            {
                role = "Organizer",
                organizerPermissions = Array.Empty<string>(),
            }),
            Encoding.UTF8,
            "application/json");
        return request;
    }

    private static HttpRequestMessage AuthenticatedRequest(
        HttpMethod method,
        string path,
        string subject)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                CreateToken(subject));
        return request;
    }

    private static string CreateToken(string subject)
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

    private sealed record RealtimeChangePayload(Guid GroupId, long GroupVersion);

    private sealed record RealtimeRevocationPayload(Guid GroupId);

    private sealed record RealtimeGamePayload(
        Guid GroupId,
        Guid? ResourceId,
        long ResourceVersion);
}
