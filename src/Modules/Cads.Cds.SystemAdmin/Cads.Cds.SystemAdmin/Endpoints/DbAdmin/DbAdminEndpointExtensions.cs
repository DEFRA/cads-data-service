using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.BuildingBlocks.Infrastructure.Identity;
using Cads.Cds.SystemAdmin.Application.DbAdmin.Services;
using Cads.Cds.SystemAdmin.Core.DTOs.DbAdmin;
using Cads.Cds.SystemAdmin.Endpoints.DbAdmin.Requests;
using Cads.Cds.SystemAdmin.Endpoints.DbAdmin.Responses;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Cads.Cds.SystemAdmin.Endpoints.DbAdmin;

public static class DbAdminEndpointExtensions
{
    public static void CreateDbAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var dbAdmin = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthenticationConstants.AadDbAdminExecutePolicy)
            .WithTags("DbAdmin")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        dbAdmin.MapPost($"/db-admin-execute-command", DbAdminExecuteCommand)
            .Produces<DbAdminCommandResponse>(StatusCodes.Status200OK);

        dbAdmin.MapPost($"/db-admin-cts-import", DbAdminCtsImport)
            .Produces<DbAdminCommandResponse>(StatusCodes.Status200OK);
    }

    private static async Task<DbAdminCommandResponse> DbAdminExecuteCommand(
        DbAdminExecuteCommandRequest request,
        IValidator<DbAdminExecuteCommandRequest> validator,
        IDbAdminExecuteCommandService service,
        HttpContext httpContext,
        ILogger<DbAdminExecuteCommandRequest> logger,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        if (logger.IsEnabled(LogLevel.Information))
        {
            var userName = httpContext.User.GetDisplayName();
            logger.LogInformation("User {User}: Executing DB Admin command: {Command} with args: {Args}", userName, request.Command, request.Args);
        }

        var requestDto = new DbAdminExecuteCommandRequestDto(request.Command, request.Args);
        var result = await service.ExecuteAsync(requestDto, cancellationToken);

        return new DbAdminCommandResponse(
            request.Command,
            result.RootElement
        );
    }

    private static async Task<DbAdminCommandResponse> DbAdminCtsImport(
        DbAdminCtsImportRequest request,
        IValidator<DbAdminCtsImportRequest> validator,
        IDbAdminExecuteCommandService service,
        HttpContext httpContext,
        ILogger<DbAdminCtsImportRequest> logger,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        if (logger.IsEnabled(LogLevel.Information))
        {
            var userName = httpContext.User.GetDisplayName();
            logger.LogInformation("User {User}: Executing DB Admin cts import: {Command} with run id: {Args}", userName, request.Command, request.Args);
        }
        var requestDto = new DbAdminCtsImportRequestDto(request.Command, request.Args);
        var result = await service.ExecuteAsync(requestDto, cancellationToken);

        return new DbAdminCommandResponse(
            request.Command,
            result.RootElement
        );
    }
}