using Cads.Cds.BuildingBlocks.Core.Correlation;
using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.BuildingBlocks.Infrastructure.Identity;
using Cads.Cds.SystemAdmin.Application.Promotion.Channels;
using Cads.Cds.SystemAdmin.Core.Promotion;
using Cads.Cds.SystemAdmin.Endpoints.DbAdmin.Requests;
using Cads.Cds.SystemAdmin.Endpoints.Promotion.Requests;
using Cads.Cds.SystemAdmin.Endpoints.Promotion.Responses;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cads.Cds.SystemAdmin.Endpoints.Promotion;

public static class PromotionEndpointExtensions
{
    /// <summary>
    /// Special endpoint to trigger a data import plan using cron workers.
    /// </summary>
    /// <param name="app"></param>
    public static void CreatePromotionEndpoints(this IEndpointRouteBuilder app)
    {
        var promote = app.MapGroup("/promote")
            .RequireAuthorization(AuthenticationConstants.AadDbAdminExecutePolicy)
            .WithTags("Promotion")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        promote.MapPost("/{type}", PromoteImport)
            .Produces<PromoteImportResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static IResult PromoteImport(
        [FromRoute] PromotionType type,
        [FromBody] PromoteImportRequest request,
        IPromotionJobQueue queue,
        HttpContext httpContext,
        IOptions<PromotionOptions> promotionOptions,
        ILogger<DbAdminCtsImportRequest> logger)
    {
        if (!promotionOptions.Value.IsEnabled(type))
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("PromotionType: {PromotionType} for parallel import is not active.", type);
            }
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Promotion for parallel import type is not active");
        }

        var userName = httpContext.User.GetDisplayName();
        var correlationId = CorrelationIdContext.Value ?? Guid.NewGuid().ToString();

        if (!queue.TryEnqueue(type, correlationId, request.DeleteSource, userName))
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("User {User}: Promote import rejected, a plan is already queued or running", userName);
            }

            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Import plan already in progress",
                detail: "An import plan is already queued or running. Check the 'runs' command on 'db-admin-cts-import' for the outcome.");
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("User {User}: Queued import promotion", userName);
        }

        return Results.Accepted(value: new PromoteImportResponse(
            correlationId,
            "Accepted",
            "Import promotion started. This can take 20-30 minutes. Poll the 'runs' command on 'db-admin-cts-import'; the new run appears with status 'ready' when planning completes."));
    }
}