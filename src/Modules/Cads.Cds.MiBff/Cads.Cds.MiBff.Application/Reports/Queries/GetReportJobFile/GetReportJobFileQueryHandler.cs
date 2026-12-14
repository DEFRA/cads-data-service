using Cads.Cds.BuildingBlocks.Application.Queries;
using Cads.Cds.BuildingBlocks.Core.Exceptions;
using Cads.Cds.BuildingBlocks.Core.OpenXml;
using Cads.Cds.MiBff.Application.Reports.Jobs;
using Cads.Cds.MiBff.Application.Reports.Routing;
using Cads.Cds.MiBff.Application.Reports.Routing.Abstractions;
using Cads.Cds.MiBff.Application.Reports.Storage;
using Cads.Cds.MiBff.Application.Uow;
using Cads.Cds.MiBff.Core.Domain.Entities;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using Cads.Cds.MiBff.Core.DTOs.Reports;
using System.Text.Json;

namespace Cads.Cds.MiBff.Application.Reports.Queries.GetReportJobFile;

public class GetReportJobFileQueryHandler(
    IMiReportJobRepository reportJobRepository,
    IReportJobQueryBuilder queryBuilder,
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

        var query = queryBuilder.Build(job);
        var storageKey = ReportStorageKeys.For(query.GetType(), job.ReportJobId);

        var decrypted = await reportFileStore.GetAsync(storageKey, cancellationToken);

        if (!reportKeyModelRegistry.TryGetModelType(job.ReportKey, out var modelType))
        {
            throw new NonRetryableException($"Report job {request.JobId} does not have a valid model type.");
        }

        await using (decrypted)
        {
            if (request.FileType == ReportFileType.Json)
            {
                if (request.PageSize != 0)
                {
                    return await BuildPagedJsonResultAsync(decrypted, request.Page, request.PageSize, cancellationToken);
                }
                // If no page size is specified, return the entire JSON result.
                var result = await JsonSerializer.DeserializeAsync<IReadOnlyList<JsonElement>>(decrypted, JsonSerializerOptions.Web, cancellationToken)
                             ?? new List<JsonElement>(Array.Empty<JsonElement>());
                return new JsonReportResult(result);
            }

            await using var xlsxStream = await openXmlReportGenerator.GenerateFromJsonAsync(
                decrypted, modelType!, cancellationToken: cancellationToken);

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

    private static async Task<JsonReportResult> BuildPagedJsonResultAsync(
        Stream decrypted, int requestedPage, int pageSize, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, requestedPage);
        var skip = (long)(page - 1) * pageSize;

        var items = new List<JsonElement>(pageSize);
        var hasMore = false;
        long index = 0;

        await foreach (var element in JsonSerializer.DeserializeAsyncEnumerable<JsonElement>(
            decrypted, JsonSerializerOptions.Web, cancellationToken))
        {
            if (index >= skip && items.Count < pageSize)
            {
                // Clone: the element is only valid for the duration of this iteration.
                items.Add(element.Clone());
            }
            else if (index >= skip + pageSize)
            {
                hasMore = true;
                break;
            }

            index++;
        }

        return new JsonReportResult(new PagedReportPayload
        {
            Page = page,
            PageSize = pageSize,
            HasMore = hasMore,
            Items = items
        });
    }
}