using Cads.Cds.BuildingBlocks.Core.Exceptions;
using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.SystemAdmin.Application.Imports.Repositories;
using Cads.Cds.SystemAdmin.Application.Teardown.Channels;
using Cads.Cds.SystemAdmin.Endpoints.Teardown.Requests;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Cads.Cds.SystemAdmin.Endpoints.Teardown;

public static class TeardownEndpointExtensions
{
    public static void CreateTeardownEndpoints(this IEndpointRouteBuilder app)
    {
        var teardown = app.MapGroup("/teardown")
            .RequireAuthorization(AuthenticationConstants.DefaultPolicy)
            .WithTags("Teardown")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        teardown.MapPost(string.Empty, QueueTeardown)
            .Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> QueueTeardown(
        [FromBody] TeardownRequest request,
        IValidator<TeardownRequest> validator,
        ISystemAdminFileImportRepository fileImportRepository,
        ITeardownJobQueue queue,
        ILogger<TeardownRequest> logger,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var isKnownGroupKey = await fileImportRepository.Query()
            .AnyAsync(x => x.GroupKey == request.GroupKey, cancellationToken);

        if (!isKnownGroupKey)
        {
            throw new NotFoundException("Group key", request.GroupKey);
        }

        if (!queue.TryEnqueue(request.GroupKey))
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("Teardown rejected for group key {GroupKey}, the teardown queue is full", request.GroupKey);
            }

            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Teardown queue is full",
                detail: "Too many teardowns are waiting. Try again later.");
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Queued teardown for group key {GroupKey}", request.GroupKey);
        }

        return Results.Accepted();
    }
}