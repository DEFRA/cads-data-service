using Asp.Versioning;
using Cads.Cds.BuildingBlocks.Application;
using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.BuildingBlocks.Infrastructure.Json;
using Cads.Cds.Ingester.Application.Commands.AnimalMovements;
using Cads.Cds.Ingester.Core.Domain.Enums;
using Cads.Cds.Ingester.Core.DTOs.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Cads.Cds.Ingester.Controllers.AnimalMovements.v1;

[ApiController]
[Tags("AnimalMovements")]
[ApiVersion("1.0")]
[Authorize(Policy = AuthenticationConstants.DefaultPolicy)]
[Route("api/v{version:apiVersion}/nation/{nation}/animal-movements")]
public class AnimalMovementsV1Controller(IRequestExecutor executor, ILogger<AnimalMovementsV1Controller> logger) : ControllerBase
{
    /// <summary>
    /// Create a new nation animal movement record.
    /// Supports the AnimalMovement JSON schema v1.3.
    /// </summary>
    /// <param name="nation">A single <see cref="Nation"/> value.</param>
    /// <param name="request">A single <see cref="AnimalMovementMessage"/></param>
    /// <returns>A single <see cref="IngestionDto"/></returns>
    [HttpPost]
    [ProducesResponseType(typeof(IngestionDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> PostAnimalMovementsV1(
        Nation nation,
        [FromBody] AnimalMovementMessage request)
    {
        if (logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug("Received animal movements request for {Nation} at {Timestamp}", nation, DateTime.UtcNow);
        }

        var payload = JsonSerializer.Serialize(request, JsonDefaults.DefaultOptionsWithIndented);
        var command = new AnimalMovementByNationCommand(nation, 1.0, payload);
        var response = await executor.ExecuteCommand(command);

        if (logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug("Received animal movements request for {Nation} at {Timestamp}", nation, DateTime.UtcNow);
        }

        return Accepted(response);
    }
}