using Asp.Versioning;
using Cads.Cds.BuildingBlocks.Application;
using Cads.Cds.BuildingBlocks.Application.Attributes;
using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.StorageBridge.Application.S3Import.Commands;
using Cads.Cds.StorageBridge.Controllers.Requests;
using Cads.Cds.StorageBridge.Controllers.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Cads.Cds.StorageBridge.Controllers;

[ApiController]
[InternalApi]
[ApiVersion("1.0")]
[Authorize(Policy = AuthenticationConstants.DefaultPolicy)]
[Route("api/v{version:apiVersion}/cads/storage/[controller]")]
public class S3ImportController(IRequestExecutor executor) : ControllerBase
{
    private readonly IRequestExecutor _executor = executor;

    /// <summary>
    /// Used to import file data from csv by SourceKey or an existing FileImportId.
    /// </summary>
    /// <param name="request">A single <see cref="S3CsvImportRequest"/></param>
    /// <param name="cancellationToken">A single <see cref="CancellationToken"/></param>
    /// <returns>A single <see cref="JobResponse"/></returns>
    [HttpPost("csv-import")]
    [ProducesResponseType(typeof(JobResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> ExecuteCsvImport([FromBody] S3CsvImportRequest request, CancellationToken cancellationToken)
    {
        var command = new S3CsvImportCommand
        {
            FileImportId = request.FileImportId,
            SourceKey = request.SourceKey,
            Delimiter = request.Delimiter,
            ForceResetImportStatus = request.ForceResetImportStatus
        };

        var jobId = await _executor.ExecuteCommand(command, cancellationToken);

        return Accepted(new JobResponse(jobId));
    }

    /// <summary>
    /// Used to import static data from sql files by file name (SourceKey).
    /// </summary>
    /// <param name="request">A single <see cref="S3SqlImportRequest"/></param>
    /// <param name="cancellationToken">A single <see cref="CancellationToken"/></param>
    /// <returns>A single <see cref="JobResponse"/></returns>
    [HttpPost("sql-import")]
    [ProducesResponseType(typeof(JobResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> ExecuteSqlImport([FromBody] S3SqlImportRequest request, CancellationToken cancellationToken)
    {
        var command = new S3SqlImportCommand
        {
            SourceKey = request.SourceKey
        };

        var jobId = await _executor.ExecuteCommand(command, cancellationToken);

        return Accepted(new JobResponse(jobId));
    }
}