using Cads.Cds.BuildingBlocks.Application.Queries;
using Cads.Cds.BuildingBlocks.Core.Exceptions;
using Cads.Cds.BuildingBlocks.Core.OpenXml;
using Cads.Cds.MiBff.Application.Reports.Routing;
using Cads.Cds.MiBff.Application.Reports.Routing.Abstractions;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Application.Uow;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using Cads.Cds.MiBff.Core.DTOs.Reports;

namespace Cads.Cds.MiBff.Application.Reports.Queries.GetReportJobFile;

public class GetReportJobFileQueryHandler(
    IMiReportJobRepository reportJobRepository,
    IReportFileStore reportFileStore,
    IReportKeyModelRegistry reportKeyModelRegistry,
    IOpenXmlReportGenerator openXmlReportGenerator,
    ICadsMiReportPublisher cadsMiReportPublisher,
    IMiBffUnitOfWork unitOfWork)
    : IQueryHandler<GetReportJobFileQuery, IReportResult>
{
    public async Task<IReportResult> Handle(GetReportJobFileQuery request, CancellationToken cancellationToken)
    {
        var job = await reportJobRepository.GetByReportJobIdAsync(request.JobId, cancellationToken)
            ?? throw new NotFoundException(nameof(MiReportJob), request.JobId);

        if (!string.Equals(job.ReportKey, request.ReportKey, StringComparison.Ordinal))
        {
            throw new NotFoundException(nameof(MiReportJob), request.JobId);
        }

        if (job.Status != ReportJobStatus.Complete)
        {
            throw new NonRetryableException($"Report job {request.JobId} is not complete.");
        }

        var jsonKey = ReportStorageKeys.Json(job.ReportKey, job.ReportJobId);

        if (request.FileType == ReportFileType.Json)
        {
            // The portal server fetches this JSON itself, so it needs a link it can reach from inside the
            // container network, not the browser-facing public endpoint.
            var jsonLink = reportFileStore.GetInternalDownloadLink(jsonKey);
            return new RedirectReportResult(jsonLink.Url, jsonLink.ExpiresAt);
        }

        if (!reportKeyModelRegistry.TryGetModelType(job.ReportKey, out var modelType))
        {
            throw new NonRetryableException($"Report job {request.JobId} does not have a valid model type.");
        }

        await using var json = await reportFileStore.GetAsync(jsonKey, cancellationToken);

        await using var xlsxStream = await openXmlReportGenerator.GenerateFromJsonAsync(
            json, modelType!, cancellationToken: cancellationToken);

        // Generation can overlap cleanup. Recheck under a row lock and hold it through
        // publication so a late upload cannot recreate a file after cleanup has deleted it.
        var downloadLink = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var currentJob = await reportJobRepository.GetByReportJobIdForUpdateAsync(job.ReportJobId, ct);
            if (currentJob?.Status != ReportJobStatus.Complete)
            {
                throw new NonRetryableException($"Report job {request.JobId} is not complete.");
            }

            return await cadsMiReportPublisher.PublishXlsxAsync(
                job.ReportKey, job.ReportJobId, xlsxStream, ct);
        }, cancellationToken);

        return new RedirectReportResult(downloadLink.Url, downloadLink.ExpiresAt);
    }
}