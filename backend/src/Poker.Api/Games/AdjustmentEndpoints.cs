using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Poker.Application.Authorization;
using Poker.Application.Financial;
using Poker.Domain.Financial;

namespace Poker.Api.Games;

public static class AdjustmentEndpoints
{
    private sealed record ProtectedPreview(ActorIdentity Actor, Guid GroupId, Guid GameId, AutoAdjustmentPreview Preview);
    private sealed record ProtectedPreviewV2(
        string ActorFingerprint, Guid GroupId, Guid GameId, long Version, string PreviewFingerprint);
    private const string PreviewTokenV2Prefix = "v2.";
    private const int MaxPreviewTokenLength = 131072;
    private const int MaxV2PreviewTokenLength = 1024;
    private const string StaleUncommittedProblemType = "urn:poker-ai:adjustment:stale-uncommitted";

    private static string ActorFingerprint(ActorIdentity actor) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(actor)));

    public static void MapAdjustments(this RouteGroupBuilder groups)
    {
        var routes = groups.MapGroup("/{groupId:guid}/games/{gameId:guid}/adjustments");
        routes.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            try
            {
                return await next(context);
            }
            catch (AdjustmentValidationException error)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["adjustments"] = [error.Message],
                });
            }
        });
        routes.MapGet("", async Task<IResult> (
            Guid groupId, Guid gameId, HttpContext context, IAdjustments service,
            CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var ledger = await service.ReadAdjustmentsAsync(actor, groupId, gameId, cancellationToken);
            return ledger is null ? TypedResults.NotFound() : TypedResults.Ok(ledger);
        })
        .WithName("ReadGameAdjustments")
        .WithSummary("Read original and corrected poker results and adjustment history")
        .Produces<AdjustmentLedger>()
        .ProducesValidationProblem()
        .Produces(401)
        .Produces(404);

        routes.MapGet("/auto-preview", async Task<IResult> (
            Guid groupId, Guid gameId, HttpContext context, IAdjustments service,
            IDataProtectionProvider protection,
            CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var ledger = await service.ReadAdjustmentsAsync(actor, groupId, gameId, cancellationToken);
            if (ledger is null) return TypedResults.NotFound();
            if (!ledger.CanAdjust) return TypedResults.Forbid();
            var preview = AutoAdjustmentPreviewBuilder.Create(ledger);
            var proof = new ProtectedPreviewV2(
                ActorFingerprint(actor), groupId, gameId, preview.Version,
                AutoAdjustmentPreviewFingerprint.Create(preview));
            var token = PreviewTokenV2Prefix + protection.CreateProtector("PokerAi.AutoAdjustmentPreview.v2")
                .Protect(JsonSerializer.Serialize(proof));
            if (token.Length > MaxV2PreviewTokenLength)
                throw new InvalidOperationException("The protected Auto Adjust preview exceeds its size limit.");
            return TypedResults.Ok(new AutoAdjustmentPreviewResponse(
                preview.Version, preview.Discrepancy, preview.Lines, token));
        })
        .WithName("PreviewAutoAdjustments")
        .WithSummary("Preview proportional automatic adjustments without recording them")
        .Produces<AutoAdjustmentPreviewResponse>()
        .ProducesValidationProblem()
        .Produces(401)
        .Produces(403)
        .Produces(404);

        routes.MapPost("/auto-confirm", async Task<IResult> (
            Guid groupId, Guid gameId, AutoAdjustmentConfirmationRequest request,
            [FromHeader(Name = "Idempotency-Key")] string key, HttpContext context,
            IAdjustments service, IDataProtectionProvider protection, CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            if (string.IsNullOrWhiteSpace(request.PreviewToken) || request.PreviewToken.Length > MaxPreviewTokenLength
                || (request.PreviewToken.StartsWith(PreviewTokenV2Prefix, StringComparison.Ordinal)
                    && request.PreviewToken.Length > MaxV2PreviewTokenLength))
                throw new AdjustmentValidationException("Review a valid Auto Adjust preview first.");
            AutoAdjustmentReview? reviewed;
            try
            {
                if (request.PreviewToken.StartsWith(PreviewTokenV2Prefix, StringComparison.Ordinal))
                {
                    var json = protection.CreateProtector("PokerAi.AutoAdjustmentPreview.v2")
                        .Unprotect(request.PreviewToken[PreviewTokenV2Prefix.Length..]);
                    var proof = JsonSerializer.Deserialize<ProtectedPreviewV2>(json);
                    if (proof is null || proof.ActorFingerprint != ActorFingerprint(actor)
                        || proof.GroupId != groupId || proof.GameId != gameId
                        || proof.Version != request.ExpectedVersion
                        || string.IsNullOrEmpty(proof.PreviewFingerprint))
                        throw new AdjustmentValidationException("Review a valid Auto Adjust preview first.");
                    reviewed = new AutoAdjustmentReview(proof.Version, proof.PreviewFingerprint);
                }
                else
                {
                    var json = protection.CreateProtector("PokerAi.AutoAdjustmentPreview.v1")
                        .Unprotect(request.PreviewToken);
                    var proof = JsonSerializer.Deserialize<ProtectedPreview>(json);
                    if (proof is null || proof.Actor != actor || proof.GroupId != groupId || proof.GameId != gameId
                        || proof.Preview is null || proof.Preview.Version != request.ExpectedVersion)
                        throw new AdjustmentValidationException("Review a valid Auto Adjust preview first.");
                    reviewed = new AutoAdjustmentReview(
                        proof.Preview.Version, AutoAdjustmentPreviewFingerprint.Create(proof.Preview));
                }
            }
            catch (AdjustmentValidationException)
            {
                reviewed = null;
            }
            catch (CryptographicException)
            {
                reviewed = null;
            }
            catch (JsonException)
            {
                reviewed = null;
            }
            var correlation = context.Response.Headers["X-Correlation-ID"].ToString();
            if (string.IsNullOrWhiteSpace(correlation) || correlation.Length > 128)
                correlation = context.TraceIdentifier;
            var result = await service.ConfirmAutoAdjustmentAsync(
                actor, groupId, gameId, request, reviewed, key, correlation, cancellationToken);
            if (reviewed is null && result.Status is not (FinancialCommandStatus.Succeeded
                or FinancialCommandStatus.StaleUncommitted))
                throw new AdjustmentValidationException("Review a valid Auto Adjust preview first.");
            return result.Status switch
            {
                FinancialCommandStatus.Succeeded => TypedResults.Ok(result.Value!),
                FinancialCommandStatus.NotFound => TypedResults.NotFound(),
                FinancialCommandStatus.Forbidden => TypedResults.Forbid(),
                FinancialCommandStatus.StaleUncommitted => StaleUncommitted(),
                _ => TypedResults.Conflict(),
            };
        })
        .WithName("ConfirmAutoAdjustments")
        .WithSummary("Confirm the reviewed automatic adjustments atomically")
        .Produces<AutoAdjustmentReceipt>()
        .ProducesValidationProblem()
        .Produces(401)
        .Produces(403)
        .Produces(404)
        .ProducesProblem(409);

        routes.MapPost("", async Task<IResult> (
            Guid groupId, Guid gameId, AdjustmentRequest request,
            [FromHeader(Name = "Idempotency-Key")] string key, HttpContext context,
            IAdjustments service, CancellationToken cancellationToken) =>
        {
            var actor = ActorIdentityResolver.Resolve(context.User);
            if (actor is null) return TypedResults.Unauthorized();
            var correlation = context.Response.Headers["X-Correlation-ID"].ToString();
            if (string.IsNullOrWhiteSpace(correlation) || correlation.Length > 128)
                correlation = context.TraceIdentifier;
            var result = await service.RecordAdjustmentAsync(
                actor, groupId, gameId, request, key, correlation, cancellationToken);
            return result.Status switch
            {
                FinancialCommandStatus.Succeeded => TypedResults.Ok(result.Value!),
                FinancialCommandStatus.NotFound => TypedResults.NotFound(),
                FinancialCommandStatus.Forbidden => TypedResults.Forbid(),
                FinancialCommandStatus.StaleUncommitted => StaleUncommitted(),
                _ => TypedResults.Conflict(),
            };
        })
        .WithName("RecordGameAdjustment")
        .WithSummary("Record a manual discrepancy adjustment")
        .Produces<AdjustmentReceipt>()
        .ProducesValidationProblem()
        .Produces(401)
        .Produces(403)
        .Produces(404)
        .ProducesProblem(409);
    }

    private static IResult StaleUncommitted() => TypedResults.Problem(
        statusCode: StatusCodes.Status409Conflict,
        type: StaleUncommittedProblemType,
        title: "The adjustment was not recorded and its game version is outdated.");
}
