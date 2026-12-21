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
