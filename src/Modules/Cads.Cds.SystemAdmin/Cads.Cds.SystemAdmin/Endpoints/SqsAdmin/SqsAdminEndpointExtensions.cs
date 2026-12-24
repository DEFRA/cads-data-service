using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.SystemAdmin.Application.SqsAdmin.Services;
using Cads.Cds.SystemAdmin.Core.DTOs.SqsAdmin;
using Cads.Cds.SystemAdmin.Endpoints.SqsAdmin.Requests;
using Cads.Cds.SystemAdmin.Endpoints.SqsAdmin.Responses;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Cads.Cds.SystemAdmin.Endpoints.SqsAdmin;

public static class SqsAdminEndpointExtensions
{
    public static void CreateSqsAdminEndpoints(this IEndpointRouteBuilder app)
    {
        const string sqsQueuesRouteSegment = "/sqs/queues";

        app.MapGet(sqsQueuesRouteSegment, GetQueues)
            .RequireAuthorization(AuthenticationConstants.AadSqsAdminExecutePolicy)
            .ExcludeFromDescription();

        app.MapGet($"{sqsQueuesRouteSegment}/{{queue}}/metrics", GetMetrics)
            .RequireAuthorization(AuthenticationConstants.AadSqsAdminExecutePolicy)
            .ExcludeFromDescription();

        app.MapGet($"{sqsQueuesRouteSegment}/{{queue}}/messages", GetMessages)
            .RequireAuthorization(AuthenticationConstants.AadSqsAdminExecutePolicy)
            .ExcludeFromDescription();

        app.MapGet($"{sqsQueuesRouteSegment}/{{queue}}/dlq/messages", GetDlqMessages)
            .RequireAuthorization(AuthenticationConstants.AadSqsAdminExecutePolicy)
            .ExcludeFromDescription();

        app.MapGet($"{sqsQueuesRouteSegment}/{{queue}}/dlq/metrics", GetDlqMetrics)
            .RequireAuthorization(AuthenticationConstants.AadSqsAdminExecutePolicy)
            .ExcludeFromDescription();

        app.MapPost($"{sqsQueuesRouteSegment}/{{queue}}/dlq/replay", ReplayMessagesToQueue)
            .RequireAuthorization(AuthenticationConstants.AadSqsAdminExecutePolicy)
            .ExcludeFromDescription();

        app.MapPost($"{sqsQueuesRouteSegment}/{{queue}}/dlq/replay/{{messageId}}", ReplayMessageToQueue)
            .RequireAuthorization(AuthenticationConstants.AadSqsAdminExecutePolicy)
            .ExcludeFromDescription();
    }

    private static async Task<IResult> GetQueues(
        ISqsAdminService service,
        ILogger<GetQueuesResponse> logger,
        CancellationToken cancellationToken)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Getting queues");
        }
        var queues = await service.GetQueuesAsync(cancellationToken);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Retrieved {QueueCount} queues", queues.Count);
        }
        return Results.Ok(new GetQueuesResponse(queues));
    }

    private static async Task<IResult> GetMetrics(
        [FromRoute] string queue,
        ISqsAdminService service,
        ILogger<GetQueuesResponse> logger,
        CancellationToken cancellationToken)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Getting metrics for queue {Queue}", queue);
        }
        var metrics = await service.GetMetricsAsync(queue, cancellationToken);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Retrieved metrics for queue {Queue}", queue);
        }
        return Results.Ok(new GetQueueMetricsResponse(queue, metrics));
    }

    private static async Task<IResult> GetDlqMetrics(
        [FromRoute] string queue,
        ISqsAdminService service,
        ILogger<GetQueuesResponse> logger,
        CancellationToken cancellationToken)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Getting DLQ metrics for queue {Queue}", queue);
        }
        var metrics = await service.GetDlqMetricsAsync(queue, cancellationToken);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Retrieved DLQ metrics for queue {Queue}", queue);
        }
        return Results.Ok(new GetQueueMetricsResponse(queue, metrics));
    }

    private static async Task<IResult> GetDlqMessages(
        [FromRoute] string queue,
        ISqsAdminService service,
        ILogger<GetQueuesResponse> logger,
        CancellationToken cancellationToken,
        [FromQuery] int maxMessages = 0)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Getting DLQ messages for queue {Queue}", queue);
        }
        var request = new PeekMessagesRequestDto(
            queue,
            maxMessages > 0 ? maxMessages : 10);

        var messages = await service.PeekDlqMessagesAsync(request, cancellationToken);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Retrieved {MessageCount} DLQ messages for queue {Queue}", messages.Count, queue);
        }
        return Results.Ok(new GetQueueMessagesResponse(queue, messages));
    }

    private static async Task<IResult> GetMessages(
        [FromRoute] string queue,
        ISqsAdminService service,
        ILogger<GetQueuesResponse> logger,
        CancellationToken cancellationToken,
        [FromQuery] int maxMessages = 0)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Getting messages for queue {Queue}", queue);
        }
        var request = new PeekMessagesRequestDto(
            queue,
            maxMessages > 0 ? maxMessages : 10);

        var messages = await service.PeekMessagesAsync(request, cancellationToken);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("[API SqsAdminEndpoint]: Retrieved {MessageCount} messages for queue {Queue}", messages.Count, queue);
        }
        return Results.Ok(new GetQueueMessagesResponse(queue, messages));
    }

    private static async Task<IResult> ReplayMessagesToQueue(
        [FromRoute] string queue,
        ReplayDlqRequest request,
        IValidator<ReplayDlqRequest> validator,
        ISqsAdminService service,
        HttpContext httpContext,
        ILogger<ReplayDlqRequest> logger,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        if (logger.IsEnabled(LogLevel.Information))
        {
            var user = httpContext.User.Identity!.Name;
            logger.LogInformation(
                "User {User}: Replaying DLQ messages for queue {Queue} with BatchSize: {BatchSize}",
                user, queue, request.BatchSize);
        }

        var result = await service.ReplayDlqAsync(
            new ReplayDlqRequestDto(queue, request.BatchSize ?? 0),
            cancellationToken);

        return Results.Ok(new ReplayDlqResponse(queue, result.Moved, result.Failed, result.Errors));
    }

    private static async Task<IResult> ReplayMessageToQueue(
        [FromRoute] string queue,
        [FromRoute] string messageId,
        ISqsAdminService service,
        HttpContext httpContext,
        ILogger<ReplayDlqRequest> logger,
        CancellationToken cancellationToken)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            var user = httpContext.User.Identity!.Name;
            logger.LogInformation(
                "User {User}: Replaying DLQ message {MessageId} for queue {Queue}",
                user, messageId, queue);
        }

        var result = await service.ReplayDlqMessageAsync(
            new ReplayDlqMessageRequestDto(queue, messageId),
            cancellationToken);

        return Results.Ok(new ReplayDlqMessageResponse(queue, messageId, result.Moved, result.Failed, result.Errors));
    }
}