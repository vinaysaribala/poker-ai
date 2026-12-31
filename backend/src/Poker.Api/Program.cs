using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Poker.Application.Authorization;
using Poker.Application.Status;
using Poker.Domain.Authorization;
using Poker.Infrastructure.Status;
using Microsoft.EntityFrameworkCore;
using Poker.Infrastructure.Persistence;
using Poker.Application.Groups;
using Poker.Application.Games;
using Poker.Application.Financial;
using Poker.Api.Groups;
using Poker.Api.Games;
using Poker.Api.Realtime;
using Poker.Api.Invitations;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 256 * 1024;
});

builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        var components = document.Components ??= new OpenApiComponents();
        var schemes = components.SecuritySchemes
            ??= new Dictionary<string, IOpenApiSecurityScheme>();
        schemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Validated bearer token using the configured issuer and audience.",
        };
        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, context, _) =>
    {
        if (context.Description.ActionDescriptor.EndpointMetadata
            .OfType<IAuthorizeData>()
            .Any())
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = [],
            });
        }

        return Task.CompletedTask;
    });
});
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(allowIntegerValues: false));
});
builder.Services.AddHealthChecks();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var authority = builder.Configuration["Authentication:Authority"];
        if (!string.IsNullOrWhiteSpace(authority))
        {
            options.Authority = authority;
        }

        var issuer = builder.Configuration["Authentication:Issuer"];
        var audience = builder.Configuration["Authentication:Audience"];
        options.Audience = audience;
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(2),
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Path.StartsWithSegments("/hubs/realtime")
                    && string.IsNullOrEmpty(context.Token)
                    && context.Request.Query.TryGetValue("access_token", out var accessToken))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSignalR();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["correlationId"] =
            context.HttpContext.Response.Headers["X-Correlation-ID"].FirstOrDefault();
    };
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("status", limiterOptions =>
    {
        limiterOptions.PermitLimit = 100;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueLimit = 0;
    });
    options.AddPolicy("invitations", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst("iss")?.Value + "|" + context.User.FindFirst("sub")?.Value,
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        }));
});
var localInvitations = new LocalInvitationOptions(
    builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Invitations:EnableLocalCapture"));
builder.Services.AddSingleton(localInvitations);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDataProtection();
builder.Services.AddSingleton<IInvitationProtection, InvitationProtection>();
builder.Services.AddScoped<IInvitations, InvitationStore>();
builder.Services.AddScoped<IProfileClaims, InvitationStore>();
if (localInvitations.Enabled) builder.Services.AddHostedService<LocalInvitationMailbox>();
builder.Services.AddScoped<IStatusProvider, ServiceStatusProvider>();
builder.Services.AddScoped<StatusQuery>();
builder.Services.AddScoped<IGroupMembershipStore, GroupMembershipStore>();
builder.Services.AddScoped<IGroupMembershipService, GroupMembershipService>();
builder.Services.AddSingleton(services => new LocalOwnershipTransferOptions(
    services.GetRequiredService<IHostEnvironment>().IsDevelopment()
    && services.GetRequiredService<IConfiguration>().GetValue<bool>("OwnershipTransfers:EnableLocalSynthetic")));
builder.Services.AddScoped<IOwnershipTransfers, OwnershipTransferStore>();
builder.Services.AddScoped<IGroupStore, GroupStore>();
builder.Services.AddScoped<IGroupService, GroupService>();
builder.Services.AddScoped<IGameStore, GameStore>();
builder.Services.AddScoped<IBuyIns, GameStore>();
builder.Services.AddScoped<IGameService, GameService>();
builder.Services.AddScoped<IParticipantPlanning, GameStore>();
builder.Services.AddScoped<IFinancialCommandTransaction, FinancialCommandTransaction>();
builder.Services.AddSingleton<IRealtimeDeliveryAccess, RealtimeDeliveryAccess>();
builder.Services.AddSingleton<IRealtimeSubscriptionCoordinator, RealtimeSubscriptionCoordinator>();
builder.Services.AddHostedService<RealtimeOutboxDispatcher>();
builder.Services.AddScoped<IReturns, GameStore>();
builder.Services.AddScoped<IExpenses, GameStore>();
builder.Services.AddScoped<IReversals, GameStore>();
builder.Services.AddScoped<IAdjustments, GameStore>();
builder.Services.AddDbContext<PokerDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("PokerDatabase"));
});

var app = builder.Build();

app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(correlationId))
    {
        correlationId = Guid.NewGuid().ToString("N");
    }

    context.Response.Headers["X-Correlation-ID"] = correlationId;
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";

    await next();
});

app.UseExceptionHandler(exceptionHandler =>
{
    exceptionHandler.Run(async context =>
    {
        var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Guid.NewGuid().ToString("N");
        }

        context.Response.Headers["X-Correlation-ID"] = correlationId;
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";

        var exception = context.Features
            .Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()
            ?.Error;

        var isMalformedJson =
            exception is JsonException
            || exception is BadHttpRequestException badRequest
                && badRequest.StatusCode == StatusCodes.Status400BadRequest;

        if (!isMalformedJson)
        {
            throw exception ?? new InvalidOperationException("Unhandled exception.");
        }

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/problem+json";
        var payload = JsonSerializer.Serialize(new
        {
            type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
            title = "Invalid request",
            status = StatusCodes.Status400BadRequest,
            detail = "The request body must be valid JSON.",
            errors = new Dictionary<string, string[]>
            {
                ["requestBody"] = ["The request body contains malformed JSON."],
            },
            correlationId = context.Response.Headers["X-Correlation-ID"].FirstOrDefault(),
        });
        await context.Response.WriteAsync(payload);
    });
});
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapOpenApi("/openapi/{documentName}.json");
app.MapInvitations();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
});

var status = app.MapGroup("/api/v1")
    .WithTags("Status")
    .RequireRateLimiting("status");

status.MapGet("/status", async (
    StatusQuery query,
    CancellationToken cancellationToken) =>
{
    var result = await query.GetAsync(cancellationToken);
    return TypedResults.Ok(result);
}).WithName("GetApiStatus")
    .WithSummary("Get the API foundation status")
    .Produces<Poker.Domain.ApiStatus>(StatusCodes.Status200OK)
    .Produces<HttpValidationProblemDetails>(
        StatusCodes.Status429TooManyRequests,
        "application/problem+json");

status.MapPost("/echo", IResult (EchoRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Message))
    {
        return TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["message"] = ["The message is required."],
        });
    }

    if (request.Message.Length > 100)
    {
        return TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["message"] = ["The message cannot exceed 100 characters."],
        });
    }

    return TypedResults.Ok(new EchoResponse(request.Message));
}).WithName("EchoStatusMessage")
    .WithSummary("Validate and echo a bounded synthetic message")
    .Produces<EchoResponse>(StatusCodes.Status200OK)
    .Produces<HttpValidationProblemDetails>(
        StatusCodes.Status400BadRequest,
        "application/problem+json");

var groups = app.MapGroup("/api/v1/groups")
    .WithTags("Group authorization")
    .RequireAuthorization();

groups.MapGroupAdministration();
groups.MapGameAdministration();
groups.MapParticipantPlans();
groups.MapBuyIns();
groups.MapExpenses();
app.MapOwnershipTransfers();

groups.MapGet("/{groupId:guid}/access", async Task<IResult> (
    Guid groupId,
    HttpContext context,
    IGroupMembershipService service,
    CancellationToken cancellationToken) =>
{
    var actor = ActorIdentityResolver.Resolve(context.User);
    if (actor is null)
    {
        return TypedResults.Unauthorized();
    }

    var access = await service.GetAccessAsync(actor, groupId, cancellationToken);
    return access is null
        ? TypedResults.NotFound()
        : TypedResults.Ok(access);
})
    .WithName("GetGroupAccess")
    .WithSummary("Get the authenticated member's group access")
    .Produces<GroupAccessView>(StatusCodes.Status200OK)
    .Produces(StatusCodes.Status401Unauthorized)
    .Produces(StatusCodes.Status404NotFound);

groups.MapPut("/{groupId:guid}/members/{memberAccountId:guid}", async Task<IResult> (
    Guid groupId,
    Guid memberAccountId,
    UpdateGroupMemberRequest request,
    HttpContext context,
    IGroupMembershipService service,
    IRealtimeSubscriptionCoordinator coordinator,
    CancellationToken cancellationToken) =>
{
    var actor = ActorIdentityResolver.Resolve(context.User);
    if (actor is null)
    {
        return TypedResults.Unauthorized();
    }

    var correlationId = context.Response.Headers["X-Correlation-ID"].ToString();
    var result = await coordinator.ExecuteAccessChangeAsync(
        groupId,
        memberAccountId,
        token => service.UpdateMemberAsync(
            actor,
            groupId,
            memberAccountId,
            request.Role,
            request.OrganizerPermissions,
            correlationId,
            token),
        cancellationToken);
    return ToHttpResult(result);
})
    .WithName("UpdateGroupMember")
    .WithSummary("Update an existing member's role and organizer permissions")
    .Produces(StatusCodes.Status204NoContent)
    .Produces(StatusCodes.Status400BadRequest)
    .Produces(StatusCodes.Status401Unauthorized)
    .Produces(StatusCodes.Status403Forbidden)
    .Produces(StatusCodes.Status404NotFound)
    .Produces(StatusCodes.Status409Conflict);

groups.MapDelete("/{groupId:guid}/members/{memberAccountId:guid}", async Task<IResult> (
    Guid groupId,
    Guid memberAccountId,
    HttpContext context,
    IGroupMembershipService service,
    IRealtimeSubscriptionCoordinator coordinator,
    CancellationToken cancellationToken) =>
{
    var actor = ActorIdentityResolver.Resolve(context.User);
    if (actor is null)
    {
        return TypedResults.Unauthorized();
    }

    var correlationId = context.Response.Headers["X-Correlation-ID"].ToString();
    var result = await coordinator.ExecuteAccessChangeAsync(
        groupId,
        memberAccountId,
        token => service.RevokeMemberAsync(
            actor,
            groupId,
            memberAccountId,
            correlationId,
            token),
        cancellationToken);
    return ToHttpResult(result);
})
    .WithName("RevokeGroupMember")
    .WithSummary("Revoke an existing member's access to the group")
    .Produces(StatusCodes.Status204NoContent)
    .Produces(StatusCodes.Status401Unauthorized)
    .Produces(StatusCodes.Status403Forbidden)
    .Produces(StatusCodes.Status404NotFound)
    .Produces(StatusCodes.Status409Conflict);

groups.MapDelete("/{groupId:guid}/membership", async Task<IResult> (
    Guid groupId,
    HttpContext context,
    IGroupMembershipService service,
    IGroupMembershipStore membershipStore,
    IRealtimeSubscriptionCoordinator coordinator,
    CancellationToken cancellationToken) =>
{
    var actor = ActorIdentityResolver.Resolve(context.User);
    if (actor is null)
    {
        return TypedResults.Unauthorized();
    }

    var correlationId = context.Response.Headers["X-Correlation-ID"].ToString();
    var access = await membershipStore.GetAccessStateAsync(
        actor,
        groupId,
        cancellationToken);
    var result = access is null
        ? await service.LeaveGroupAsync(actor, groupId, correlationId, cancellationToken)
        : await coordinator.ExecuteAccessChangeAsync(
            groupId,
            access.AccountId,
            token => service.LeaveGroupAsync(actor, groupId, correlationId, token),
            cancellationToken);
    return ToHttpResult(result);
})
    .WithName("LeaveGroup")
    .WithSummary("Revoke the authenticated member's access to the group")
    .Produces(StatusCodes.Status204NoContent)
    .Produces(StatusCodes.Status401Unauthorized)
    .Produces(StatusCodes.Status403Forbidden)
    .Produces(StatusCodes.Status404NotFound)
    .Produces(StatusCodes.Status409Conflict);

groups.MapReturns();
groups.MapReversals();
groups.MapAdjustments();

app.MapHub<GameRealtimeHub>("/hubs/realtime")
    .RequireAuthorization();

app.Run();

static IResult ToHttpResult(MembershipCommandStatus status) =>
    status switch
    {
        MembershipCommandStatus.Succeeded => TypedResults.NoContent(),
        MembershipCommandStatus.NotFound => TypedResults.NotFound(),
        MembershipCommandStatus.Forbidden => TypedResults.Forbid(),
        MembershipCommandStatus.Invalid => TypedResults.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["request"] = ["The requested membership change is invalid."],
            }),
        MembershipCommandStatus.Conflict => TypedResults.Conflict(),
        _ => throw new InvalidOperationException(
            $"Unsupported membership command status: {status}."),
    };

public sealed record EchoRequest(string Message);
public sealed record EchoResponse(string Message);
public sealed record UpdateGroupMemberRequest
{
    public required GroupRole Role { get; init; }
    public required OrganizerPermission[]? OrganizerPermissions { get; init; }
}

public partial class Program;
