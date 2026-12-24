using Asp.Versioning;
using Cads.Cds.BuildingBlocks.Application;
using Cads.Cds.BuildingBlocks.Infrastructure.Authentication.Configuration;
using Cads.Cds.StorageBridge.Application.S3Import.Commands;
using Cads.Cds.StorageBridge.Controllers.Requests;
using Cads.Cds.StorageBridge.Controllers.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cads.Cds.StorageBridge.Controllers;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[ApiVersion("1.0")]
[Authorize(Policy = AuthenticationConstants.DefaultPolicy)]
[Route("api/v{version:apiVersion}/cads/storage/[controller]")]
public class S3ImportController(IRequestExecutor executor) : ControllerBase
{
    private readonly IRequestExecutor _executor = executor;

    [HttpPost("csv-import")]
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

    [HttpPost("sql-import")]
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