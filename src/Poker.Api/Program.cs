using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Poker.Application.Status;
using Poker.Infrastructure.Status;
using Microsoft.EntityFrameworkCore;
using Poker.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 256 * 1024;
});

builder.Services.AddOpenApi("v1");
builder.Services.AddHealthChecks();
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
});
builder.Services.AddScoped<IStatusProvider, ServiceStatusProvider>();
builder.Services.AddScoped<StatusQuery>();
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
app.UseRateLimiter();

app.MapOpenApi("/openapi/{documentName}.json");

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

app.Run();

public sealed record EchoRequest(string Message);
public sealed record EchoResponse(string Message);

public partial class Program;
