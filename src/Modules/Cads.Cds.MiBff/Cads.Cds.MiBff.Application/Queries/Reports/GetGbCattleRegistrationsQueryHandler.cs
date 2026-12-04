using Cads.Cds.BuildingBlocks.Application.Queries;
using Cads.Cds.MiBff.Core.Domain.Repositories;
using Cads.Cds.MiBff.Core.DTOs.Reports;
using System.Text.Json;

namespace Cads.Cds.MiBff.Application.Queries.Reports;

public class GetGbCattleRegistrationsQueryHandler(IMiBirthSummaryRepository birthSummaryRepository)
    : IQueryHandler<GetGbCattleRegistrationsQuery, FileReportResult>
{
    public async Task<FileReportResult> Handle(GetGbCattleRegistrationsQuery query, CancellationToken cancellationToken)
    {
        var fromDate = new DateOnly(query.Year, query.Month, 1);
        var toDate = fromDate.AddMonths(1);

        var data = await birthSummaryRepository.GetBirthSummaryAsync(fromDate, toDate, cancellationToken);

        var dataStream = new MemoryStream();
        await JsonSerializer.SerializeAsync(dataStream, data, JsonSerializerOptions.Web, cancellationToken);
        dataStream.Position = 0;

        return new FileReportResult(
            dataStream,
            $"{query.ReportKey}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json",
            "application/json"
        );
    }
}