using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.SystemAdmin.Application.Generation.Dispatchers;
using Cads.Cds.SystemAdmin.Core.DTOs.Generation;
using Cads.Cds.SystemAdmin.Endpoints.Generation.Requests;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.Cads.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.Cts.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsAudit.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.GraphQL.Schemas.CtsTransactions.Contexts;
using Cads.Cds.SystemAdmin.Infrastructure.Data.Utils;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Cads.Cds.SystemAdmin.Endpoints.Generation;

public static class GenerationEndpointExtensions
{
    public static void CreateGenerationEndpoints(this IEndpointRouteBuilder app)
    {
        var generation = app.MapGroup("/generation")
            .RequireAuthorization(AuthenticationConstants.DefaultPolicy)
            .WithTags("Generation")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        generation.MapPost(string.Empty, GenerateScenario)
            .Produces<CreateGenerationResponseDto>(StatusCodes.Status200OK);

        generation.MapPost("/dependencies", GenerateScenarioWithDependencies)
            .Produces<CreateDependencyGenerationResponseDto>(StatusCodes.Status200OK);

        generation.MapGet("/scenarios", GetScenarios)
            .Produces<GetScenariosResponseDto>(StatusCodes.Status200OK);

        generation.MapGet("/cads/{tableName}/dependencies", GetDependencies<CadsGQDbContext>)
            .Produces<IReadOnlyList<string>>(StatusCodes.Status200OK);

        generation.MapGet("/cts/{tableName}/dependencies", GetDependencies<CtsGQDbContext>)
            .Produces<IReadOnlyList<string>>(StatusCodes.Status200OK);

        generation.MapGet("/cts-audit/{tableName}/dependencies", GetDependencies<CtsAuditGQDbContext>)
            .Produces<IReadOnlyList<string>>(StatusCodes.Status200OK);

        generation.MapGet("/cts-transactions/{tableName}/dependencies", GetDependencies<CtsTransactionsGQDbContext>)
            .Produces<IReadOnlyList<string>>(StatusCodes.Status200OK);

    }

    private static async Task<IResult> GenerateScenario(
        [FromBody] CreateGenerationRequest request,
        IValidator<CreateGenerationRequest> validator,
        IScenarioGenerationDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var createGenerationRequestDto = new CreateGenerationRequestDto
        {
            Scenario = request.Scenario,
            RowCount = request.RowCount,
            BatchId = request.BatchId,
            UpdateBusinessKeys = request.UpdateBusinessKeys,
            DeleteBusinessKeys = request.DeleteBusinessKeys
        };

        var result = await dispatcher.DispatchAsync(createGenerationRequestDto, cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> GenerateScenarioWithDependencies(
        [FromBody] CreateDependencyGenerationRequest request,
        IValidator<CreateDependencyGenerationRequest> validator,
        IScenarioGenerationDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var requestDto = new CreateDependencyGenerationRequestDto
        {
            Scenario = request.Scenario,
            RowCount = request.RowCount,
            BatchId = request.BatchId,
            DependencyOverrides = request.DependencyOverrides?.ToDictionary(
                kvp => kvp.Key,
                kvp => new CreateGenerationRequestDto
                {
                    Scenario = kvp.Value.Scenario,
                    RowCount = kvp.Value.RowCount,
                    BatchId = kvp.Value.BatchId
                }
            )
        };

        var result = await dispatcher.DispatchAsync(requestDto, cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> GetScenarios(IScenarioGenerationDispatcher dispatcher)
    {
        var response = new GetScenariosResponseDto
        {
            Scenarios = dispatcher.Scenarios.Select(i => new ScenarioDto { Name = i.Key, TableName = i.Value.TableName })
        };

        return Results.Ok(response);
    }

    private static async Task<IResult> GetDependencies<T>(ITableDependencyGraph<T> dependencyGraph, [FromRoute] string tableName)
        where T : DbContext
    {
        var response = dependencyGraph.DependenciesOf(tableName);

        return Results.Ok(response);
    }
}