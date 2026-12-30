using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Poker.Application.Authorization;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Persistence;
using Poker.Infrastructure.Persistence.Entities;

namespace Poker.Api.IntegrationTests;

public sealed class GroupAuthorizationApiTests : IAsyncLifetime
{
    private const string Issuer = "https://issuer.synthetic.invalid";
    private const string Audience = "poker-api";
    private const string OwnerSubject = "synthetic-owner";
    private const string PlayerSubject = "synthetic-player";
    private const string ForeignOrganizerSubject = "synthetic-foreign-organizer";
    private static readonly SymmetricSecurityKey TestSigningKey = new(
        Encoding.UTF8.GetBytes("synthetic-auth02-signing-key-for-integration-only"));

    private readonly string _databaseName = $"poker_ai_auth02_{Guid.NewGuid():N}";
    private string _adminConnectionString = "";
    private string _testConnectionString = "";
    private WebApplicationFactory<Program>? _factory;
    private Guid _groupId;
    private Guid _foreignGroupId;
    private Guid _playerAccountId;
    private Guid _foreignOrganizerAccountId;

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
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:PokerDatabase"] = _testConnectionString,
                        ["Authentication:Issuer"] = Issuer,
                        ["Authentication:Audience"] = Audience,
                        ["OwnershipTransfers:EnableLocalSynthetic"] = "true",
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
                            IssuerSigningKey = TestSigningKey,
                            ClockSkew = TimeSpan.Zero,
                        };
                    });
            });
        });

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        await db.Database.MigrateAsync();

        var owner = new UserAccountEntity
        {
            Id = Guid.NewGuid(),
            Issuer = Issuer,
            Subject = OwnerSubject,
        };
        var player = new UserAccountEntity
        {
            Id = Guid.NewGuid(),
            Issuer = Issuer,
            Subject = PlayerSubject,
        };
        var foreignOrganizer = new UserAccountEntity
        {
            Id = Guid.NewGuid(),
            Issuer = Issuer,
            Subject = ForeignOrganizerSubject,
        };
        var foreignOwner = new UserAccountEntity
        {
            Id = Guid.NewGuid(),
            Issuer = Issuer,
            Subject = "synthetic-foreign-owner",
        };
        var group = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "Synthetic authorization group",
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        var foreignGroup = new PokerGroupEntity
        {
            Id = Guid.NewGuid(),
            Name = "Synthetic foreign group",
            CurrencyCode = "USD",
            TimeZoneId = "UTC",
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.AddRange(
            owner,
            player,
            foreignOrganizer,
            foreignOwner,
            group,
            foreignGroup,
            new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                AccountId = owner.Id,
                Role = GroupRole.Owner,
            },
            new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                AccountId = player.Id,
                Role = GroupRole.Player,
            },
            new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = foreignGroup.Id,
                AccountId = foreignOwner.Id,
                Role = GroupRole.Owner,
            },
            new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = foreignGroup.Id,
                AccountId = owner.Id,
                Role = GroupRole.Player,
            },
            new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = foreignGroup.Id,
                AccountId = foreignOrganizer.Id,
                Role = GroupRole.Organizer,
            });
        await db.SaveChangesAsync();
        _groupId = group.Id;
        _foreignGroupId = foreignGroup.Id;
        _playerAccountId = player.Id;
        _foreignOrganizerAccountId = foreignOrganizer.Id;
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
    public async Task GroupRoutesRequireAuthenticationEnforceScopeAndAuthorizeMemberChanges()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();

        var anonymousResponse = await client.GetAsync(
            $"/api/v1/groups/{_groupId}/access");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var playerAccessRequest = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{_groupId}/access",
            PlayerSubject);
        var playerAccessResponse = await client.SendAsync(playerAccessRequest);
        Assert.Equal(HttpStatusCode.OK, playerAccessResponse.StatusCode);
        using var playerAccess = JsonDocument.Parse(
            await playerAccessResponse.Content.ReadAsStringAsync());
        Assert.Equal("Player", playerAccess.RootElement.GetProperty("role").GetString());
        Assert.Contains(
            "ReadOwnData",
            playerAccess.RootElement.GetProperty("allowedOperations")
                .EnumerateArray()
                .Select(item => item.GetString()));
        Assert.DoesNotContain(
            "CreateGames",
            playerAccess.RootElement.GetProperty("allowedOperations")
                .EnumerateArray()
                .Select(item => item.GetString()));

        using var crossGroupRequest = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{_foreignGroupId}/access",
            PlayerSubject);
        var crossGroupResponse = await client.SendAsync(crossGroupRequest);
        Assert.Equal(HttpStatusCode.NotFound, crossGroupResponse.StatusCode);

        foreach (var invalidToken in new[]
        {
            CreateToken(PlayerSubject, issuer: "https://wrong-issuer.synthetic.invalid"),
            CreateToken(PlayerSubject, audience: "wrong-audience"),
            CreateToken(PlayerSubject, expires: DateTime.UtcNow.AddMinutes(-1)),
        })
        {
            using var invalidTokenRequest = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/groups/{_groupId}/access");
            invalidTokenRequest.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue(
                    "Bearer",
                    invalidToken);
            var invalidTokenResponse = await client.SendAsync(invalidTokenRequest);
            Assert.Equal(HttpStatusCode.Unauthorized, invalidTokenResponse.StatusCode);
        }

        using var deniedUpdateRequest = AuthenticatedRequest(
            HttpMethod.Put,
            $"/api/v1/groups/{_groupId}/members/{_playerAccountId}",
            PlayerSubject);
        deniedUpdateRequest.Content = new StringContent(
            "{\"role\":\"Organizer\",\"organizerPermissions\":null}",
            Encoding.UTF8,
            "application/json");
        var deniedUpdateResponse = await client.SendAsync(deniedUpdateRequest);
        Assert.Equal(HttpStatusCode.Forbidden, deniedUpdateResponse.StatusCode);

        using var incompleteUpdateRequest = AuthenticatedRequest(
            HttpMethod.Put,
            $"/api/v1/groups/{_groupId}/members/{_playerAccountId}",
            OwnerSubject);
        incompleteUpdateRequest.Content = new StringContent(
            "{}",
            Encoding.UTF8,
            "application/json");
        var incompleteUpdateResponse = await client.SendAsync(incompleteUpdateRequest);
        Assert.Equal(HttpStatusCode.BadRequest, incompleteUpdateResponse.StatusCode);

        using var ownerUpdateRequest = AuthenticatedRequest(
            HttpMethod.Put,
            $"/api/v1/groups/{_groupId}/members/{_playerAccountId}",
            OwnerSubject);
        ownerUpdateRequest.Content = new StringContent(
            "{\"role\":\"Organizer\",\"organizerPermissions\":null}",
            Encoding.UTF8,
            "application/json");
        var ownerUpdateResponse = await client.SendAsync(ownerUpdateRequest);
        Assert.Equal(HttpStatusCode.NoContent, ownerUpdateResponse.StatusCode);

        using var updatedAccessRequest = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{_groupId}/access",
            PlayerSubject);
        var updatedAccessResponse = await client.SendAsync(updatedAccessRequest);
        Assert.Equal(HttpStatusCode.OK, updatedAccessResponse.StatusCode);
        using var updatedAccess = JsonDocument.Parse(
            await updatedAccessResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            "Organizer",
            updatedAccess.RootElement.GetProperty("role").GetString());
        Assert.Contains(
            "CreateGames",
            updatedAccess.RootElement.GetProperty("allowedOperations")
                .EnumerateArray()
                .Select(item => item.GetString()));

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Equal(
            1,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == _playerAccountId.ToString("N")
                && item.Operation == "membership.role.updated"));

        using var ownerLeaveRequest = AuthenticatedRequest(
            HttpMethod.Delete,
            $"/api/v1/groups/{_groupId}/membership",
            OwnerSubject);
        var ownerLeaveResponse = await client.SendAsync(ownerLeaveRequest);
        Assert.Equal(HttpStatusCode.Forbidden, ownerLeaveResponse.StatusCode);

        using var playerLeaveRequest = AuthenticatedRequest(
            HttpMethod.Delete,
            $"/api/v1/groups/{_groupId}/membership",
            PlayerSubject);
        var playerLeaveResponse = await client.SendAsync(playerLeaveRequest);
        Assert.Equal(HttpStatusCode.NoContent, playerLeaveResponse.StatusCode);

        using var postLeaveAccessRequest = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{_groupId}/access",
            PlayerSubject);
        var postLeaveAccessResponse = await client.SendAsync(postLeaveAccessRequest);
        Assert.Equal(HttpStatusCode.NotFound, postLeaveAccessResponse.StatusCode);
    }

    [Fact]
    public async Task ForeignGroupMutationsUseThatGroupsMembershipAndRevokeAccessImmediately()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();

        using var ownerAccessRequest = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{_groupId}/access",
            OwnerSubject);
        var ownerAccessResponse = await client.SendAsync(ownerAccessRequest);
        Assert.Equal(HttpStatusCode.OK, ownerAccessResponse.StatusCode);
        using var ownerAccess = JsonDocument.Parse(
            await ownerAccessResponse.Content.ReadAsStringAsync());
        Assert.Equal("Owner", ownerAccess.RootElement.GetProperty("role").GetString());

        using var foreignPlayerAccessRequest = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{_foreignGroupId}/access",
            OwnerSubject);
        var foreignPlayerAccessResponse = await client.SendAsync(foreignPlayerAccessRequest);
        Assert.Equal(HttpStatusCode.OK, foreignPlayerAccessResponse.StatusCode);
        using var foreignPlayerAccess = JsonDocument.Parse(
            await foreignPlayerAccessResponse.Content.ReadAsStringAsync());
        Assert.Equal(
            "Player",
            foreignPlayerAccess.RootElement.GetProperty("role").GetString());

        using var foreignUpdateRequest = AuthenticatedRequest(
            HttpMethod.Put,
            $"/api/v1/groups/{_foreignGroupId}/members/{_foreignOrganizerAccountId}",
            OwnerSubject);
        foreignUpdateRequest.Content = new StringContent(
            "{\"role\":\"Player\",\"organizerPermissions\":null}",
            Encoding.UTF8,
            "application/json");
        var foreignUpdateResponse = await client.SendAsync(foreignUpdateRequest);
        Assert.Equal(HttpStatusCode.Forbidden, foreignUpdateResponse.StatusCode);

        using var foreignRevokeRequest = AuthenticatedRequest(
            HttpMethod.Delete,
            $"/api/v1/groups/{_foreignGroupId}/members/{_foreignOrganizerAccountId}",
            OwnerSubject);
        var foreignRevokeResponse = await client.SendAsync(foreignRevokeRequest);
        Assert.Equal(HttpStatusCode.Forbidden, foreignRevokeResponse.StatusCode);

        using var foreignLeaveRequest = AuthenticatedRequest(
            HttpMethod.Delete,
            $"/api/v1/groups/{_foreignGroupId}/membership",
            PlayerSubject);
        var foreignLeaveResponse = await client.SendAsync(foreignLeaveRequest);
        Assert.Equal(HttpStatusCode.NotFound, foreignLeaveResponse.StatusCode);

        await using (var verifyScope = _factory.Services.CreateAsyncScope())
        {
            var verifyDb = verifyScope.ServiceProvider
                .GetRequiredService<PokerDbContext>();
            var foreignOrganizerMembership = await verifyDb.Memberships
                .AsNoTracking()
                .SingleAsync(item =>
                    item.GroupId == _foreignGroupId
                    && item.AccountId == _foreignOrganizerAccountId);
            Assert.Equal(GroupRole.Organizer, foreignOrganizerMembership.Role);
            Assert.Null(foreignOrganizerMembership.RevokedAt);
            Assert.Equal(
                0,
                await verifyDb.AuditEvents.CountAsync(item =>
                    item.TargetGroupId == _foreignGroupId
                    && item.Target == _foreignOrganizerAccountId.ToString("N")));
            Assert.False(await verifyDb.Memberships.AnyAsync(item =>
                item.GroupId == _foreignGroupId
                && item.AccountId == _playerAccountId));
            Assert.Equal(
                0,
                await verifyDb.AuditEvents.CountAsync(item =>
                    item.TargetGroupId == _foreignGroupId
                    && item.Target == _playerAccountId.ToString("N")));
        }

        using var authorizedRevokeRequest = AuthenticatedRequest(
            HttpMethod.Delete,
            $"/api/v1/groups/{_groupId}/members/{_playerAccountId}",
            OwnerSubject);
        var authorizedRevokeResponse = await client.SendAsync(authorizedRevokeRequest);
        Assert.Equal(HttpStatusCode.NoContent, authorizedRevokeResponse.StatusCode);

        await using (var verifyScope = _factory.Services.CreateAsyncScope())
        {
            var verifyDb = verifyScope.ServiceProvider
                .GetRequiredService<PokerDbContext>();
            var revokedMembership = await verifyDb.Memberships
                .AsNoTracking()
                .SingleAsync(item =>
                    item.GroupId == _groupId
                    && item.AccountId == _playerAccountId);
            Assert.NotNull(revokedMembership.RevokedAt);
            Assert.Equal(
                1,
                await verifyDb.AuditEvents.CountAsync(item =>
                    item.TargetGroupId == _groupId
                    && item.Target == _playerAccountId.ToString("N")
                    && item.Operation == "membership.revoked"));
        }

        using var revokedAccessRequest = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{_groupId}/access",
            PlayerSubject);
        var revokedAccessResponse = await client.SendAsync(revokedAccessRequest);
        Assert.Equal(HttpStatusCode.NotFound, revokedAccessResponse.StatusCode);
    }

    [Fact]
    public async Task OrganizerManagementPermissionsAuthorizeIndependentAndCombinedChanges()
    {
        Assert.NotNull(_factory);
        var memberManager = CreateAccount("synthetic-member-manager");
        var permissionManager = CreateAccount("synthetic-permission-manager");
        var combinedManager = CreateAccount("synthetic-combined-manager");
        var roleTarget = CreateAccount("synthetic-role-target");
        var permissionTarget = CreateAccount("synthetic-permission-target");
        var combinedTarget = CreateAccount("synthetic-combined-target");
        var demotionTarget = CreateAccount("synthetic-demotion-target");

        await using (var seedScope = _factory.Services.CreateAsyncScope())
        {
            var seedDb = seedScope.ServiceProvider.GetRequiredService<PokerDbContext>();
            seedDb.AddRange(
                memberManager,
                permissionManager,
                combinedManager,
                roleTarget,
                permissionTarget,
                combinedTarget,
                demotionTarget,
                CreateMembership(
                    _groupId,
                    memberManager,
                    GroupRole.Organizer,
                    OrganizerPermission.ManageMembers),
                CreateMembership(
                    _groupId,
                    permissionManager,
                    GroupRole.Organizer,
                    OrganizerPermission.ManageOrganizerPermissions),
                CreateMembership(
                    _groupId,
                    combinedManager,
                    GroupRole.Organizer,
                    OrganizerPermission.ManageMembers
                    | OrganizerPermission.ManageOrganizerPermissions),
                CreateMembership(_groupId, roleTarget, GroupRole.Player),
                CreateMembership(
                    _groupId,
                    permissionTarget,
                    GroupRole.Organizer,
                    OrganizerPermission.CreateGames | OrganizerPermission.ManageExpenses),
                CreateMembership(_groupId, combinedTarget, GroupRole.Player),
                CreateMembership(
                    _groupId,
                    demotionTarget,
                    GroupRole.Organizer,
                    OrganizerPermission.CreateGames));
            await seedDb.SaveChangesAsync();
        }

        using var client = _factory.CreateClient();
        var memberManagerOperations = await GetAllowedOperationsAsync(
            client,
            _groupId,
            "synthetic-member-manager");
        Assert.Contains("ManageMembers", memberManagerOperations);
        Assert.DoesNotContain("ManageOrganizerPermissions", memberManagerOperations);

        var permissionManagerOperations = await GetAllowedOperationsAsync(
            client,
            _groupId,
            "synthetic-permission-manager");
        Assert.DoesNotContain("ManageMembers", permissionManagerOperations);
        Assert.Contains("ManageOrganizerPermissions", permissionManagerOperations);

        var combinedManagerOperations = await GetAllowedOperationsAsync(
            client,
            _groupId,
            "synthetic-combined-manager");
        Assert.Contains("ManageMembers", combinedManagerOperations);
        Assert.Contains("ManageOrganizerPermissions", combinedManagerOperations);

        using (var deniedNoOpRequest = UpdateMemberRequest(
            PlayerSubject,
            _groupId,
            roleTarget.Id,
            GroupRole.Player,
            organizerPermissions: null))
        using (var deniedNoOpResponse = await client.SendAsync(deniedNoOpRequest))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedNoOpResponse.StatusCode);
        }

        using (var deniedRoleChangeRequest = UpdateMemberRequest(
            "synthetic-permission-manager",
            _groupId,
            roleTarget.Id,
            GroupRole.Organizer,
            organizerPermissions: null))
        using (var deniedRoleChangeResponse =
            await client.SendAsync(deniedRoleChangeRequest))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedRoleChangeResponse.StatusCode);
        }

        using (var roleChangeRequest = UpdateMemberRequest(
            "synthetic-member-manager",
            _groupId,
            roleTarget.Id,
            GroupRole.Organizer,
            organizerPermissions: null))
        using (var roleChangeResponse = await client.SendAsync(roleChangeRequest))
        {
            Assert.Equal(HttpStatusCode.NoContent, roleChangeResponse.StatusCode);
        }

        using (var permissionChangeRequest = UpdateMemberRequest(
            "synthetic-permission-manager",
            _groupId,
            permissionTarget.Id,
            GroupRole.Organizer,
            [OrganizerPermission.CreateGames]))
        using (var permissionChangeResponse =
            await client.SendAsync(permissionChangeRequest))
        {
            Assert.Equal(HttpStatusCode.NoContent, permissionChangeResponse.StatusCode);
        }

        using (var deniedPermissionRemovalRequest = UpdateMemberRequest(
            "synthetic-member-manager",
            _groupId,
            permissionTarget.Id,
            GroupRole.Organizer,
            []))
        using (var deniedPermissionRemovalResponse =
            await client.SendAsync(deniedPermissionRemovalRequest))
        {
            Assert.Equal(
                HttpStatusCode.Forbidden,
                deniedPermissionRemovalResponse.StatusCode);
        }

        using (var permissionRemovalRequest = UpdateMemberRequest(
            "synthetic-permission-manager",
            _groupId,
            permissionTarget.Id,
            GroupRole.Organizer,
            []))
        using (var permissionRemovalResponse =
            await client.SendAsync(permissionRemovalRequest))
        {
            Assert.Equal(HttpStatusCode.NoContent, permissionRemovalResponse.StatusCode);
        }

        using (var combinedChangeRequest = UpdateMemberRequest(
            "synthetic-combined-manager",
            _groupId,
            combinedTarget.Id,
            GroupRole.Organizer,
            [OrganizerPermission.CreateGames]))
        using (var combinedChangeResponse = await client.SendAsync(combinedChangeRequest))
        {
            Assert.Equal(HttpStatusCode.NoContent, combinedChangeResponse.StatusCode);
        }

        using (var deniedDemotionRequest = UpdateMemberRequest(
            "synthetic-member-manager",
            _groupId,
            demotionTarget.Id,
            GroupRole.Player,
            organizerPermissions: null))
        using (var deniedDemotionResponse = await client.SendAsync(deniedDemotionRequest))
        {
            Assert.Equal(HttpStatusCode.Forbidden, deniedDemotionResponse.StatusCode);
        }

        using (var demotionRequest = UpdateMemberRequest(
            "synthetic-combined-manager",
            _groupId,
            demotionTarget.Id,
            GroupRole.Player,
            organizerPermissions: null))
        using (var demotionResponse = await client.SendAsync(demotionRequest))
        {
            Assert.Equal(HttpStatusCode.NoContent, demotionResponse.StatusCode);
        }

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var roleMembership = await verifyDb.Memberships.AsNoTracking().SingleAsync(item =>
            item.GroupId == _groupId && item.AccountId == roleTarget.Id);
        Assert.Equal(GroupRole.Organizer, roleMembership.Role);
        Assert.Null(roleMembership.OrganizerPermissions);
        Assert.Equal(
            1,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == roleTarget.Id.ToString("N")
                && item.Operation == "membership.role.updated"));
        Assert.Equal(
            1,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == roleTarget.Id.ToString("N")
                && item.Operation == "membership.role.updated"
                && item.ActorAccountId == memberManager.Id));
        Assert.Equal(
            0,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == roleTarget.Id.ToString("N")
                && item.Operation == "membership.organizer_permissions.updated"));

        var permissionMembership = await verifyDb.Memberships.AsNoTracking().SingleAsync(
            item => item.GroupId == _groupId && item.AccountId == permissionTarget.Id);
        Assert.Equal(GroupRole.Organizer, permissionMembership.Role);
        Assert.Equal(0L, permissionMembership.OrganizerPermissions);

        var combinedMembership = await verifyDb.Memberships.AsNoTracking().SingleAsync(
            item => item.GroupId == _groupId && item.AccountId == combinedTarget.Id);
        Assert.Equal(GroupRole.Organizer, combinedMembership.Role);
        Assert.Equal(
            (long)OrganizerPermission.CreateGames,
            combinedMembership.OrganizerPermissions);

        var demotedMembership = await verifyDb.Memberships.AsNoTracking().SingleAsync(
            item => item.GroupId == _groupId && item.AccountId == demotionTarget.Id);
        Assert.Equal(GroupRole.Player, demotedMembership.Role);
        Assert.Null(demotedMembership.OrganizerPermissions);

        Assert.Equal(
            0,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == roleTarget.Id.ToString("N")
                && item.Operation == "membership.role.updated"
                && item.ActorAccountId == permissionManager.Id));
        Assert.Equal(
            0,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == roleTarget.Id.ToString("N")
                && item.ActorAccountId == _playerAccountId));
        Assert.Equal(
            2,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == permissionTarget.Id.ToString("N")
                && item.Operation == "membership.organizer_permissions.updated"));
        Assert.Equal(
            1,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == combinedTarget.Id.ToString("N")
                && item.Operation == "membership.role.updated"));
        Assert.Equal(
            1,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == combinedTarget.Id.ToString("N")
                && item.Operation == "membership.organizer_permissions.updated"));
        Assert.Equal(
            1,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == demotionTarget.Id.ToString("N")
                && item.Operation == "membership.organizer_permissions.updated"));
        Assert.Equal(
            1,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == demotionTarget.Id.ToString("N")
                && item.Operation == "membership.role.updated"));
        Assert.Equal(
            1,
            await verifyDb.AuditEvents.CountAsync(item =>
                item.TargetGroupId == _groupId
                && item.Target == demotionTarget.Id.ToString("N")
                && item.Operation == "membership.role.updated"
                && item.ActorAccountId == combinedManager.Id));
    }

    [Fact]
    public async Task GroupCreationUsesApprovedDefaultsAndExistingMembershipIsRequiredForReads()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();
        using var request = JsonRequest(HttpMethod.Post, "/api/v1/groups/", "synthetic-new-owner",
            new { name = "Synthetic new group", timeZoneId = "America/New_York" });
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var group = document.RootElement;
        Assert.Equal("USD", group.GetProperty("currencyCode").GetString());
        Assert.Equal("America/New_York", group.GetProperty("timeZoneId").GetString());
        Assert.Equal(10m, group.GetProperty("defaultBuyInAmount").GetDecimal());
        Assert.Equal(200, group.GetProperty("defaultPointsPerBuyIn").GetInt64());
        Assert.Equal(1, group.GetProperty("settingsVersion").GetInt64());
        var groupId = group.GetProperty("id").GetGuid();
        using var ownerRead = AuthenticatedRequest(HttpMethod.Get, $"/api/v1/groups/{groupId}", "synthetic-new-owner");
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(ownerRead)).StatusCode);
        using var foreignRead = AuthenticatedRequest(HttpMethod.Get, $"/api/v1/groups/{groupId}", PlayerSubject);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(foreignRead)).StatusCode);
    }

    [Fact]
    public async Task GroupSettingsEnforceValidationPermissionsAndVersion()
    {
        Assert.NotNull(_factory);
        var organizer = CreateAccount("synthetic-settings-organizer");
        var delegated = CreateAccount("synthetic-settings-delegate");
        var gameId = Guid.NewGuid();
        var startedAt = new DateTimeOffset(2026, 3, 8, 6, 59, 0, TimeSpan.Zero);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            db.AddRange(organizer, delegated,
                CreateMembership(_groupId, organizer, GroupRole.Organizer),
                CreateMembership(_groupId, delegated, GroupRole.Organizer, OrganizerPermission.ChangeGroupSettings),
                new GameEntity
                {
                    Id = gameId,
                    GroupId = _groupId,
                    CurrencyCode = "USD",
                    TimeZoneId = "America/New_York",
                    BuyInAmount = 10m,
                    PointsPerBuyIn = 200,
                    StartedAt = startedAt,
                });
            await db.SaveChangesAsync();
        }
        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}";
        object Settings(string currency, string zone, decimal amount, long points, long version) =>
            new
            {
                name = "Updated synthetic group",
                currencyCode = currency,
                timeZoneId = zone,
                defaultBuyInAmount = amount,
                defaultPointsPerBuyIn = points,
                playerEntryMode = "OrganizerOnly",
                expectedVersion = version
            };

        using var invalid = JsonRequest(HttpMethod.Put, path, OwnerSubject, Settings("EUR", "Invalid/Zone", 0.001m, 3, 1));
        using var invalidResponse = await client.SendAsync(invalid);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        using var invalidJson = JsonDocument.Parse(await invalidResponse.Content.ReadAsStringAsync());
        var errors = invalidJson.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("currencyCode", out _));
        Assert.True(errors.TryGetProperty("timeZoneId", out _));
        Assert.True(errors.TryGetProperty("defaultBuyInAmount", out _));
        Assert.True(errors.TryGetProperty("defaultPointsPerBuyIn", out _));

        foreach (var legacyMode in new[] { "Direct", "ApprovalRequired" })
        {
            using var legacy = JsonRequest(HttpMethod.Put, path, OwnerSubject,
                new
                {
                    name = "Synthetic",
                    currencyCode = "USD",
                    timeZoneId = "UTC",
                    defaultBuyInAmount = 10m,
                    defaultPointsPerBuyIn = 200,
                    playerEntryMode = legacyMode,
                    expectedVersion = 1,
                });
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(legacy)).StatusCode);
        }

        using var missingAmount = JsonRequest(HttpMethod.Put, path, OwnerSubject,
            new
            {
                name = "Synthetic",
                currencyCode = "INR",
                timeZoneId = "UTC",
                defaultPointsPerBuyIn = 200,
                playerEntryMode = "OrganizerOnly",
                expectedVersion = 1
            });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(missingAmount)).StatusCode);
        using var denied = JsonRequest(HttpMethod.Put, path, PlayerSubject, Settings("INR", "Asia/Kolkata", 500m, 200, 1));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(denied)).StatusCode);
        using var deniedOrganizer = JsonRequest(HttpMethod.Put, path, organizer.Subject, Settings("INR", "Asia/Kolkata", 500m, 200, 1));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(deniedOrganizer)).StatusCode);
        using var changed = JsonRequest(HttpMethod.Put, path, delegated.Subject, Settings("INR", "Asia/Kolkata", 500m, 200, 1));
        using var changedResponse = await client.SendAsync(changed);
        Assert.Equal(HttpStatusCode.OK, changedResponse.StatusCode);
        using var changedJson = JsonDocument.Parse(await changedResponse.Content.ReadAsStringAsync());
        Assert.Equal(2, changedJson.RootElement.GetProperty("settingsVersion").GetInt64());
        using var stale = JsonRequest(HttpMethod.Put, path, OwnerSubject, Settings("USD", "UTC", 10m, 200, 1));
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(stale)).StatusCode);
        using var playerRead = AuthenticatedRequest(HttpMethod.Get, path, PlayerSubject);
        using var playerResponse = await client.SendAsync(playerRead);
        using var playerJson = JsonDocument.Parse(await playerResponse.Content.ReadAsStringAsync());
        Assert.Equal("INR", playerJson.RootElement.GetProperty("currencyCode").GetString());
        Assert.Equal(500m, playerJson.RootElement.GetProperty("defaultBuyInAmount").GetDecimal());
        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var existingGame = await verifyDb.Games.SingleAsync(item => item.Id == gameId);
        Assert.Equal("USD", existingGame.CurrencyCode);
        Assert.Equal("America/New_York", existingGame.TimeZoneId);
        Assert.Equal(10m, existingGame.BuyInAmount);
        Assert.Equal(startedAt, existingGame.StartedAt);
        Assert.Equal(1, await verifyDb.AuditEvents.CountAsync(item =>
            item.TargetGroupId == _groupId && item.Operation == "group.settings.updated"));
    }

    [Fact]
    public async Task PersistedGroupZoneAndUtcGameInstantsCoverDaylightSavingTransitions()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}";
        using var update = JsonRequest(HttpMethod.Put, path, OwnerSubject,
            new
            {
                name = "Synthetic daylight-saving group",
                currencyCode = "USD",
                timeZoneId = "America/New_York",
                defaultBuyInAmount = 10,
                defaultPointsPerBuyIn = 200,
                playerEntryMode = "OrganizerOnly",
                expectedVersion = 1,
            });
        using var updated = await client.SendAsync(update);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var cases = new[]
        {
            (new DateTimeOffset(2026, 3, 8, 6, 59, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 3, 8, 1, 59, 0, TimeSpan.FromHours(-5))),
            (new DateTimeOffset(2026, 3, 8, 7, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 3, 8, 3, 0, 0, TimeSpan.FromHours(-4))),
            (new DateTimeOffset(2026, 11, 1, 5, 59, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 11, 1, 1, 59, 0, TimeSpan.FromHours(-4))),
            (new DateTimeOffset(2026, 11, 1, 6, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 11, 1, 1, 0, 0, TimeSpan.FromHours(-5))),
        };
        var gameIds = cases.Select(_ => Guid.NewGuid()).ToArray();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var group = await db.Groups.AsNoTracking().SingleAsync(item => item.Id == _groupId);
            Assert.Equal("America/New_York", group.TimeZoneId);
            for (var index = 0; index < cases.Length; index++)
            {
                db.Games.Add(new GameEntity
                {
                    Id = gameIds[index],
                    GroupId = _groupId,
                    CurrencyCode = "USD",
                    TimeZoneId = group.TimeZoneId,
                    BuyInAmount = 10m,
                    PointsPerBuyIn = 200,
                    StartedAt = cases[index].Item1,
                });
            }
            await db.SaveChangesAsync();
        }

        using var read = AuthenticatedRequest(HttpMethod.Get, path, PlayerSubject);
        using var response = await client.SendAsync(read);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var zoneId = document.RootElement.GetProperty("timeZoneId").GetString();
        Assert.Equal("America/New_York", zoneId);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId!);

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var games = await verifyDb.Games.AsNoTracking()
            .Where(item => gameIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id);
        Assert.Equal(cases.Length, games.Count);
        for (var index = 0; index < cases.Length; index++)
        {
            var game = games[gameIds[index]];
            Assert.Equal(cases[index].Item1, game.StartedAt);
            Assert.Equal(TimeSpan.Zero, game.StartedAt.Offset);
            Assert.Equal(zoneId, game.TimeZoneId);
            Assert.True(cases[index].Item2.EqualsExact(TimeZoneInfo.ConvertTime(game.StartedAt, zone)));
        }
    }

    [Fact]
    public async Task ProfileManagementIsScopedToActiveOwnersAndOrganizers()
    {
        Assert.NotNull(_factory);
        var organizer = CreateAccount("synthetic-profile-organizer");
        var linkedProfileId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            db.AddRange(organizer, CreateMembership(_groupId, organizer, GroupRole.Organizer),
                new ProfileEntity { Id = linkedProfileId, GroupId = _groupId, AccountId = _playerAccountId, DisplayName = "Linked profile" });
            await db.SaveChangesAsync();
        }

        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}/profiles";
        using var create = JsonRequest(HttpMethod.Post, path, organizer.Subject, new { displayName = "Synthetic profile" });
        using var createResponse = await client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var json = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var profileId = json.RootElement.GetProperty("id").GetGuid();
        using var update = JsonRequest(HttpMethod.Put, $"{path}/{profileId}", organizer.Subject, new { displayName = "Renamed profile", expectedVersion = 1 });
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(update)).StatusCode);
        using var stale = JsonRequest(HttpMethod.Put, $"{path}/{profileId}", organizer.Subject, new { displayName = "Stale edit", expectedVersion = 1 });
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(stale)).StatusCode);
        using var player = AuthenticatedRequest(HttpMethod.Get, path, PlayerSubject);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(player)).StatusCode);
        using var linked = JsonRequest(HttpMethod.Put, $"{path}/{linkedProfileId}", organizer.Subject,
            new { displayName = "Linked change", expectedVersion = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(linked)).StatusCode);
        using var foreign = JsonRequest(HttpMethod.Put, $"/api/v1/groups/{_foreignGroupId}/profiles/{profileId}", ForeignOrganizerSubject, new { displayName = "Foreign", expectedVersion = 1 });
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(foreign)).StatusCode);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var group = await db.Groups.SingleAsync(item => item.Id == _groupId);
            group.IsArchived = true;
            await db.SaveChangesAsync();
        }
        using var archived = JsonRequest(HttpMethod.Post, path, organizer.Subject, new { displayName = "Denied" });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(archived)).StatusCode);
        using var archivedSettings = JsonRequest(HttpMethod.Put, $"/api/v1/groups/{_groupId}", OwnerSubject,
            new
            {
                name = "Synthetic",
                currencyCode = "USD",
                timeZoneId = "UTC",
                defaultBuyInAmount = 10,
                defaultPointsPerBuyIn = 200,
                playerEntryMode = "OrganizerOnly",
                expectedVersion = 1
            });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(archivedSettings)).StatusCode);
        using var archivedRead = AuthenticatedRequest(HttpMethod.Get, path, organizer.Subject);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(archivedRead)).StatusCode);
    }

    [Fact]
    public async Task OwnershipAcceptanceSerializesInPostgresAndPreservesOneAuditedOwner()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}/ownership-transfers";
        using var create = JsonRequest(HttpMethod.Post, path + "/", OwnerSubject,
            new { recipientAccountId = _playerAccountId });
        using var created = await client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var transferId = body.RootElement.GetProperty("id").GetGuid();

        using var denied = JsonRequest(HttpMethod.Post, $"{path}/{transferId}/decision", OwnerSubject, new { accept = true });
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(denied)).StatusCode);
        using var crossGroup = AuthenticatedRequest(HttpMethod.Get,
            $"/api/v1/groups/{_foreignGroupId}/ownership-transfers/", PlayerSubject);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(crossGroup)).StatusCode);

        async Task<OwnershipTransferResult> Accept()
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<IOwnershipTransfers>();
            return await service.DecideAsync(new ActorIdentity(Issuer, PlayerSubject),
                _groupId, transferId, true, "synthetic-race", CancellationToken.None);
        }
        var results = await Task.WhenAll(Accept(), Accept());
        Assert.Single(results, x => x.Status == MembershipCommandStatus.Succeeded);
        Assert.Single(results, x => x.Status == MembershipCommandStatus.Conflict);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
        var memberships = await db.Memberships.AsNoTracking().Where(x => x.GroupId == _groupId).ToArrayAsync();
        Assert.Single(memberships, x => x.Role == GroupRole.Owner && x.AccountId == _playerAccountId);
        Assert.Single(memberships, x => x.Role == GroupRole.Player && x.AccountId != _playerAccountId);
        Assert.Equal(1, await db.AuditEvents.CountAsync(x => x.TargetGroupId == _groupId
            && x.Operation == "ownership.transfer.accepted"));
    }

    [Fact]
    public async Task CompetingOwnershipRecipientsCannotBothAccept()
    {
        Assert.NotNull(_factory);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = _foreignOrganizerAccountId,
                Role = GroupRole.Player,
            });
            await db.SaveChangesAsync();
        }

        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}/ownership-transfers";
        async Task<Guid> Create(Guid recipientId)
        {
            using var request = JsonRequest(HttpMethod.Post, path + "/", OwnerSubject,
                new { recipientAccountId = recipientId });
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("id").GetGuid();
        }
        var first = await Create(_playerAccountId);
        var second = await Create(_foreignOrganizerAccountId);

        async Task<OwnershipTransferResult> Accept(Guid transferId, string subject)
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IOwnershipTransfers>()
                .DecideAsync(new ActorIdentity(Issuer, subject),
                    _groupId, transferId, true, "synthetic-race", CancellationToken.None);
        }
        var results = await Task.WhenAll(Accept(first, PlayerSubject), Accept(second, ForeignOrganizerSubject));
        Assert.Single(results, x => x.Status == MembershipCommandStatus.Succeeded);
        Assert.Single(results, x => x.Status == MembershipCommandStatus.Conflict);

        await using var verify = _factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Single(await verifyDb.Memberships.Where(x => x.GroupId == _groupId
            && x.RevokedAt == null && x.Role == GroupRole.Owner).ToArrayAsync());
        Assert.Equal(1, await verifyDb.AuditEvents.CountAsync(x => x.TargetGroupId == _groupId
            && x.Operation == "ownership.transfer.accepted"));
        Assert.Equal(1, await verifyDb.OwnershipTransfers.CountAsync(x => x.GroupId == _groupId
            && x.State == "Superseded"));
    }

    [Fact]
    public async Task OwnershipRequestsCanBeDeclinedCancelledOrExpiredWithoutRoleChanges()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}/ownership-transfers";
        async Task<Guid> Create()
        {
            using var request = JsonRequest(HttpMethod.Post, path + "/", OwnerSubject,
                new { recipientAccountId = _playerAccountId });
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("id").GetGuid();
        }

        var declined = await Create();
        using (var request = JsonRequest(HttpMethod.Post, $"{path}/{declined}/decision", PlayerSubject, new { accept = false }))
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);
        var cancelled = await Create();
        using (var request = AuthenticatedRequest(HttpMethod.Delete, $"{path}/{cancelled}", OwnerSubject))
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);
        using (var request = JsonRequest(HttpMethod.Post, $"{path}/{cancelled}/decision", PlayerSubject, new { accept = true }))
            Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(request)).StatusCode);

        var expired = await Create();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var transfer = await db.OwnershipTransfers.SingleAsync(x => x.Id == expired);
            transfer.CreatedAt = DateTimeOffset.UtcNow.AddDays(-2);
            transfer.ExpiresAt = DateTimeOffset.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }
        using (var request = JsonRequest(HttpMethod.Post, $"{path}/{expired}/decision", PlayerSubject, new { accept = true }))
            Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(request)).StatusCode);
        await using var verify = _factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<PokerDbContext>();
        Assert.Single(await verifyDb.Memberships.Where(x => x.GroupId == _groupId && x.Role == GroupRole.Owner).ToArrayAsync());
        Assert.Equal(0, await verifyDb.AuditEvents.CountAsync(x => x.TargetGroupId == _groupId
            && x.Operation == "ownership.transfer.accepted"));
    }

    [Fact]
    public async Task OwnershipTransferRequiresCurrentDelegationAndRejectsUnauthorizedCancellation()
    {
        Assert.NotNull(_factory);
        const string organizerSubject = "synthetic-transfer-organizer";
        var organizerId = Guid.NewGuid();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            db.UserAccounts.Add(new UserAccountEntity { Id = organizerId, Issuer = Issuer, Subject = organizerSubject });
            db.Memberships.Add(new MembershipEntity
            {
                Id = Guid.NewGuid(),
                GroupId = _groupId,
                AccountId = organizerId,
                Role = GroupRole.Organizer,
                OrganizerPermissions = 0,
            });
            await db.SaveChangesAsync();
        }

        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}/ownership-transfers";
        using (var request = JsonRequest(HttpMethod.Post, path + "/", organizerSubject,
            new { recipientAccountId = _playerAccountId }))
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
        using (var request = UpdateMemberRequest(OwnerSubject, _groupId, organizerId,
            GroupRole.Organizer, [OrganizerPermission.TransferOwnership]))
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);

        Guid transferId;
        using (var request = JsonRequest(HttpMethod.Post, path + "/", organizerSubject,
            new { recipientAccountId = _playerAccountId }))
        using (var response = await client.SendAsync(request))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            transferId = json.RootElement.GetProperty("id").GetGuid();
        }
        using (var request = AuthenticatedRequest(HttpMethod.Delete, $"{path}/{transferId}", PlayerSubject))
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
        using (var request = AuthenticatedRequest(HttpMethod.Delete, $"{path}/{transferId}", organizerSubject))
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);
        using (var request = JsonRequest(HttpMethod.Post, path + "/", organizerSubject,
            new { recipientAccountId = _playerAccountId }))
        using (var response = await client.SendAsync(request))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            transferId = json.RootElement.GetProperty("id").GetGuid();
        }
        using (var request = UpdateMemberRequest(OwnerSubject, _groupId, organizerId, GroupRole.Organizer, []))
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);
        using (var request = JsonRequest(HttpMethod.Post, $"{path}/{transferId}/decision", PlayerSubject, new { accept = true }))
            Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(request)).StatusCode);
        using (var request = AuthenticatedRequest(HttpMethod.Delete, $"{path}/{transferId}", organizerSubject))
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
        using (var request = AuthenticatedRequest(HttpMethod.Delete, $"{path}/{transferId}", OwnerSubject))
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task OwnershipRecipientMustRemainAnActiveMember()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}/ownership-transfers";
        using (var request = JsonRequest(HttpMethod.Post, path + "/", OwnerSubject,
            new { recipientAccountId = _foreignOrganizerAccountId }))
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(request)).StatusCode);
        Guid transferId;
        using (var request = JsonRequest(HttpMethod.Post, path + "/", OwnerSubject,
            new { recipientAccountId = _playerAccountId }))
        using (var response = await client.SendAsync(request))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            transferId = json.RootElement.GetProperty("id").GetGuid();
        }
        using (var request = AuthenticatedRequest(HttpMethod.Delete,
            $"/api/v1/groups/{_groupId}/members/{_playerAccountId}", OwnerSubject))
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);
        using (var request = JsonRequest(HttpMethod.Post, $"{path}/{transferId}/decision", PlayerSubject,
            new { accept = true }))
            Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task OwnershipAcceptanceChangesEffectiveRolesAndRejectsReplay()
    {
        Assert.NotNull(_factory);
        using var client = _factory.CreateClient();
        var path = $"/api/v1/groups/{_groupId}/ownership-transfers";
        Guid transferId;
        using (var request = JsonRequest(HttpMethod.Post, path + "/", OwnerSubject,
            new { recipientAccountId = _playerAccountId }))
        using (var response = await client.SendAsync(request))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            transferId = json.RootElement.GetProperty("id").GetGuid();
        }
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PokerDbContext>();
            var transfer = await db.OwnershipTransfers.SingleAsync(x => x.Id == transferId);
            Assert.Equal(TimeSpan.FromHours(24), transfer.ExpiresAt - transfer.CreatedAt);
        }
        using (var request = JsonRequest(HttpMethod.Post, $"{path}/{transferId}/decision", PlayerSubject, new { accept = true }))
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(request)).StatusCode);
        using (var request = JsonRequest(HttpMethod.Post, $"{path}/{transferId}/decision", PlayerSubject, new { accept = true }))
            Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(request)).StatusCode);
        Assert.Contains("TransferOwnership", await GetAllowedOperationsAsync(client, _groupId, PlayerSubject));
        Assert.DoesNotContain("TransferOwnership", await GetAllowedOperationsAsync(client, _groupId, OwnerSubject));
        Assert.DoesNotContain("ChangeGroupSettings", await GetAllowedOperationsAsync(client, _groupId, OwnerSubject));
    }

    [Theory]
    [InlineData(-1, MembershipCommandStatus.Succeeded)]
    [InlineData(0, MembershipCommandStatus.Conflict)]
    public async Task OwnershipRequestExpiresAtTheExactTwentyFourHourBoundary(
        int secondsFromExpiry, MembershipCommandStatus expected)
    {
        Assert.NotNull(_factory);
        var clock = new FixedTimeProvider(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        OwnershipTransferResult created;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var store = new OwnershipTransferStore(scope.ServiceProvider.GetRequiredService<PokerDbContext>(), clock);
            created = await store.CreateAsync(new ActorIdentity(Issuer, OwnerSubject), _groupId,
                _playerAccountId, "synthetic-expiry", CancellationToken.None);
        }
        Assert.Equal(MembershipCommandStatus.Succeeded, created.Status);
        Assert.NotNull(created.Transfer);
        clock.Now = clock.Now.AddHours(24).AddSeconds(secondsFromExpiry);
        await using var verify = _factory.Services.CreateAsyncScope();
        var decision = await new OwnershipTransferStore(
            verify.ServiceProvider.GetRequiredService<PokerDbContext>(), clock)
            .DecideAsync(new ActorIdentity(Issuer, PlayerSubject), _groupId, created.Transfer.Id,
                true, "synthetic-expiry", CancellationToken.None);
        Assert.Equal(expected, decision.Status);
    }

    [Fact]
    public async Task OwnershipEndpointsFailClosedOutsideDevelopmentEvenWhenEnabled()
    {
        Assert.NotNull(_factory);
        await using var production = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = production.CreateClient();
        using var request = AuthenticatedRequest(HttpMethod.Get,
            $"/api/v1/groups/{_groupId}/ownership-transfers/", OwnerSubject);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task OwnershipEndpointsFailClosedWithoutLocalOptIn()
    {
        Assert.NotNull(_factory);
        await using var disabled = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["OwnershipTransfers:EnableLocalSynthetic"] = "false" })));
        using var client = disabled.CreateClient();
        using var request = AuthenticatedRequest(HttpMethod.Get,
            $"/api/v1/groups/{_groupId}/ownership-transfers/", OwnerSubject);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.SendAsync(request)).StatusCode);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static HttpRequestMessage JsonRequest(HttpMethod method, string path, string subject, object body)
    {
        var request = AuthenticatedRequest(method, path, subject);
        request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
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

    private static HttpRequestMessage UpdateMemberRequest(
        string subject,
        Guid groupId,
        Guid memberAccountId,
        GroupRole role,
        OrganizerPermission[]? organizerPermissions)
    {
        var request = AuthenticatedRequest(
            HttpMethod.Put,
            $"/api/v1/groups/{groupId}/members/{memberAccountId}",
            subject);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new
            {
                role = role.ToString(),
                organizerPermissions = organizerPermissions?
                    .Select(permission => permission.ToString())
                    .ToArray(),
            }),
            Encoding.UTF8,
            "application/json");
        return request;
    }

    private static async Task<string?[]> GetAllowedOperationsAsync(
        HttpClient client,
        Guid groupId,
        string subject)
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/groups/{groupId}/access",
            subject);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        return document.RootElement
            .GetProperty("allowedOperations")
            .EnumerateArray()
            .Select(operation => operation.GetString())
            .ToArray();
    }

    private static UserAccountEntity CreateAccount(string subject) =>
        new()
        {
            Id = Guid.NewGuid(),
            Issuer = Issuer,
            Subject = subject,
        };

    private static MembershipEntity CreateMembership(
        Guid groupId,
        UserAccountEntity account,
        GroupRole role,
        OrganizerPermission? organizerPermissions = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            GroupId = groupId,
            AccountId = account.Id,
            Role = role,
            OrganizerPermissions = organizerPermissions is null
                ? null
                : (long)organizerPermissions.Value,
        };

    private static string CreateToken(
        string subject,
        string issuer = Issuer,
        string audience = Audience,
        DateTime? expires = null)
    {
        var now = DateTime.UtcNow;
        var tokenExpiry = expires ?? now.AddMinutes(5);
        var notBefore = tokenExpiry <= now
            ? tokenExpiry.AddMinutes(-5)
            : now.AddMinutes(-1);
        var token = new JwtSecurityToken(
            issuer,
            audience,
            [new Claim("sub", subject)],
            notBefore,
            tokenExpiry,
            new SigningCredentials(TestSigningKey, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
