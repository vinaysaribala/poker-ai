using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed class GameLifecycleApiTests : IAsyncLifetime
{
    private const string Issuer = "https://issuer.synthetic.invalid";
    private const string Audience = "poker-api";
    private const string OwnerSubject = "game-owner";
    private const string PlayerSubject = "game-player";
    private const string OrganizerSubject = "game-organizer";
    private const string DelegatedOrganizerSubject = "game-delegated-organizer";
    private const string DeniedOrganizerSubject = "game-denied-organizer";
    private const string ForeignSubject = "game-foreign";
    private static readonly SymmetricSecurityKey SigningKey = new(
        Encoding.UTF8.GetBytes("synthetic-game01-signing-key-for-integration-only"));

    private readonly string _databaseName = $"poker_ai_game01_{Guid.NewGuid():N}";
    private string _adminConnectionString = "";
    private string _testConnectionString = "";
    private WebApplicationFactory<Program>? _factory;
    private Guid _groupId;
    private Guid _profileA;
    private Guid _profileB;
    private Guid _profileC;
    private Guid _foreignGroupId;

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
        var builder = new NpgsqlConnectionStringBuilder(_adminConnectionString) { Database = _databaseName };
        _testConnectionString = builder.ConnectionString;

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(webBuilder =>
        {
            webBuilder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:PokerDatabase"] = _testConnectionString,
                    ["Authentication:Issuer"] = Issuer,
                    ["Authentication:Audience"] = Audience,
                }));
            webBuilder.ConfigureTestServices(services =>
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

        var owner = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = OwnerSubject };
        var player = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = PlayerSubject };
        var organizer = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = OrganizerSubject };
        var delegatedOrganizer = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = DelegatedOrganizerSubject };
        var deniedOrganizer = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = DeniedOrganizerSubject };
        var foreign = new UserAccountEntity { Id = Guid.NewGuid(), Issuer = Issuer, Subject = ForeignSubject };
        var group = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "GAME-01 synthetic",
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            DefaultBuyInAmount = 10m,
            DefaultPointsPerBuyIn = 200,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        var foreignGroup = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "Foreign synthetic",
            CurrencyCode = "INR",
            TimeZoneId = "Asia/Kolkata",
            DefaultBuyInAmount = 500m,
            DefaultPointsPerBuyIn = 1000,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        _profileA = Guid.NewGuid();
        _profileB = Guid.NewGuid();
        _profileC = Guid.NewGuid();
        _foreignGroupId = foreignGroup.Id;
        db.AddRange(
            owner,
            player,
            organizer,
            delegatedOrganizer,
            deniedOrganizer,
            foreign,
            group,
            foreignGroup,
            new MembershipEntity { Id = Guid.NewGuid(), GroupId = group.Id, AccountId = owner.Id, Role = GroupRole.Owner },
            new MembershipEntity { Id = Guid.NewGuid(), GroupId = group.Id, AccountId = player.Id, Role = GroupRole.Player },
            new MembershipEntity { Id = Guid.NewGuid(), GroupId = group.Id, AccountId = organizer.Id, Role = GroupRole.Organizer },
            new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                AccountId = delegatedOrganizer.Id,
                Role = GroupRole.Organizer,
                OrganizerPermissions = (long)OrganizerPermission.AddPlayersToGames,
            },
            new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                AccountId = deniedOrganizer.Id,
                Role = GroupRole.Organizer,
                OrganizerPermissions = (long)OrganizerPermission.None,
            },
            new MembershipEntity { Id = Guid.NewGuid(), GroupId = foreignGroup.Id, AccountId = foreign.Id, Role = GroupRole.Owner },
            new ProfileEntity { Id = _profileA, GroupId = group.Id, DisplayName = "Alex" },
            new ProfileEntity { Id = _profileB, GroupId = group.Id, DisplayName = "Sam" },
            new ProfileEntity { Id = _profileC, GroupId = group.Id, DisplayName = "Casey" });
        await db.SaveChangesAsync();
        _groupId = group.Id;
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();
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
    public async Task OwnerLifecycleAndRosterAreScopedAndVersioned()
    {
        Assert.NotNull(_factory);
        using var ownerClient = _factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(OwnerSubject));
        using var playerClient = _factory.CreateClient();
        playerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(PlayerSubject));
        using var organizerClient = _factory.CreateClient();
        organizerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(OrganizerSubject));
        using var delegatedClient = _factory.CreateClient();
        delegatedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(DelegatedOrganizerSubject));
        using var deniedOrganizerClient = _factory.CreateClient();
        deniedOrganizerClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateToken(DeniedOrganizerSubject));

        var forbidden = await playerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games",
            new { participantProfileIds = new[] { _profileA }, hostProfileId = (Guid?)_profileA });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        var playerEnd = await playerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{Guid.NewGuid()}/transitions",
            new { operation = "end", expectedVersion = 1L });
        Assert.Equal(HttpStatusCode.Forbidden, playerEnd.StatusCode);

        var create = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games",
            new { participantProfileIds = new[] { _profileA, _profileB }, hostProfileId = (Guid?)_profileA });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var createdJson = await create.Content.ReadFromJsonAsync<JsonDocument>();
        var created = createdJson!.RootElement;
        var gameId = Guid.Parse(created.GetProperty("id").GetString()!);
        var version = created.GetProperty("rowVersion").GetInt64();
        Assert.Equal("USD", created.GetProperty("currencyCode").GetString());
        Assert.Equal(10m, created.GetProperty("buyInAmount").GetDecimal());
        Assert.Equal(2, created.GetProperty("participants").GetArrayLength());

        await using (var provenanceScope = _factory.Services.CreateAsyncScope())
        {
            var provenanceDb = provenanceScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var states = await provenanceDb.GameParticipants.AsNoTracking()
                .Where(item => item.GameId == gameId)
                .Select(item => item.LifecycleState).ToArrayAsync();
            Assert.Equal(2, states.Length);
            Assert.All(states, state => Assert.Equal(ParticipantLifecycleState.Active, state));
        }

        var duplicateStart = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/transitions",
            new { operation = "start", expectedVersion = version });
        Assert.Equal(HttpStatusCode.BadRequest, duplicateStart.StatusCode);

        var foreignCrossGroup = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_foreignGroupId}/games",
            new { participantProfileIds = Array.Empty<Guid>(), hostProfileId = (Guid?)null });
        Assert.Equal(HttpStatusCode.NotFound, foreignCrossGroup.StatusCode);

        var invalidEnd = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/transitions",
            new { operation = "unknown", expectedVersion = version });
        Assert.Equal(HttpStatusCode.BadRequest, invalidEnd.StatusCode);

        var stale = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/participants",
            new { profileId = Guid.NewGuid(), isHost = false, expectedVersion = version + 1 });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var deniedAdd = await deniedOrganizerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/participants",
            new { profileId = _profileC, isHost = false, expectedVersion = version });
        Assert.Equal(HttpStatusCode.Forbidden, deniedAdd.StatusCode);

        var add = await delegatedClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/participants",
            new { profileId = _profileC, isHost = false, expectedVersion = version });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        using var addedJson = await add.Content.ReadFromJsonAsync<JsonDocument>();
        var addedVersion = addedJson!.RootElement.GetProperty("rowVersion").GetInt64();
        Assert.Equal(3, addedJson.RootElement.GetProperty("participants").GetArrayLength());
        var participantCId = addedJson.RootElement.GetProperty("participants")
            .EnumerateArray()
            .Single(item => item.GetProperty("profileId").GetString() == _profileC.ToString())
            .GetProperty("id").GetString();

        var setHost = await ownerClient.PutAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/host",
            new { participantId = Guid.Parse(participantCId!), expectedVersion = addedVersion });
        Assert.Equal(HttpStatusCode.OK, setHost.StatusCode);
        using var hostedJson = await setHost.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal(1, hostedJson!.RootElement.GetProperty("participants").EnumerateArray()
            .Count(item => item.GetProperty("isHost").GetBoolean()));

        var clearHost = await ownerClient.PutAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/host",
            new { participantId = (Guid?)null, expectedVersion = hostedJson.RootElement.GetProperty("rowVersion").GetInt64() });
        Assert.Equal(HttpStatusCode.OK, clearHost.StatusCode);
        using var clearedJson = await clearHost.Content.ReadFromJsonAsync<JsonDocument>();
        var clearedVersion = clearedJson!.RootElement.GetProperty("rowVersion").GetInt64();

        var remove = await ownerClient.DeleteAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/participants/{participantCId}?expectedVersion={clearedVersion}");
        Assert.Equal(HttpStatusCode.OK, remove.StatusCode);
        using var removedJson = await remove.Content.ReadFromJsonAsync<JsonDocument>();
        var removedVersion = removedJson!.RootElement.GetProperty("rowVersion").GetInt64();

        using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var group = await db.Groups.SingleAsync(item => item.Id == _groupId);
        group.CurrencyCode = "INR";
        group.TimeZoneId = "Asia/Kolkata";
        group.DefaultBuyInAmount = 500m;
        group.DefaultPointsPerBuyIn = 1000;
        await db.SaveChangesAsync();

        var reread = await ownerClient.GetAsync($"/api/v1/groups/{_groupId}/games/{gameId}");
        Assert.Equal(HttpStatusCode.OK, reread.StatusCode);
        using var rereadJson = await reread.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal("USD", rereadJson!.RootElement.GetProperty("currencyCode").GetString());
        Assert.Equal("UTC", rereadJson.RootElement.GetProperty("timeZoneId").GetString());
        Assert.Equal(10m, rereadJson.RootElement.GetProperty("buyInAmount").GetDecimal());
        Assert.Equal(200, rereadJson.RootElement.GetProperty("pointsPerBuyIn").GetInt64());

        var end = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/transitions",
            new { operation = "end", expectedVersion = removedVersion });
        Assert.Equal(HttpStatusCode.OK, end.StatusCode);
        using var endedJson = await end.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal("Finalized", endedJson!.RootElement.GetProperty("state").GetString());

        var endedVersion = endedJson!.RootElement.GetProperty("rowVersion").GetInt64();
        var invalidReopen = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/transitions",
            new { operation = "archive", expectedVersion = version });
        Assert.Equal(HttpStatusCode.Conflict, invalidReopen.StatusCode);

        var reopen = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/transitions",
            new { operation = "reopen", expectedVersion = endedVersion });
        Assert.Equal(HttpStatusCode.OK, reopen.StatusCode);
        using var reopenedJson = await reopen.Content.ReadFromJsonAsync<JsonDocument>();
        var reopenedVersion = reopenedJson!.RootElement.GetProperty("rowVersion").GetInt64();

        var archive = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/transitions",
            new { operation = "archive", expectedVersion = reopenedVersion });
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        using var archivedJson = await archive.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal("Archived", archivedJson!.RootElement.GetProperty("state").GetString());
        var archivedVersion = archivedJson.RootElement.GetProperty("rowVersion").GetInt64();

        var archivedWrite = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/participants",
            new { profileId = _profileC, isHost = false, expectedVersion = archivedVersion });
        Assert.Equal(HttpStatusCode.BadRequest, archivedWrite.StatusCode);

        var restore = await ownerClient.PostAsJsonAsync(
            $"/api/v1/groups/{_groupId}/games/{gameId}/transitions",
            new { operation = "restore", expectedVersion = archivedVersion });
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        using var restoredJson = await restore.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.Equal("Active", restoredJson!.RootElement.GetProperty("state").GetString());
        Assert.Equal("UTC", restoredJson.RootElement.GetProperty("timeZoneId").GetString());
        Assert.Equal(10m, restoredJson.RootElement.GetProperty("buyInAmount").GetDecimal());
    }

    private static string CreateToken(string subject)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([
                new Claim("iss", Issuer),
                new Claim("sub", subject),
            ]),
            Issuer = Issuer,
            Audience = Audience,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(
                SigningKey, SecurityAlgorithms.HmacSha256),
        };
        return new JwtSecurityTokenHandler().CreateEncodedJwt(descriptor);
    }
}
