using Cads.Cds.MiBff.Application.Queries.Reports;
using Cads.Cds.MiBff.Application.Reports.Routing.Abstractions;
using Cads.Cds.MiBff.Core.Domain.Entities;

namespace Cads.Cds.MiBff.Application.Reports.Routing;

public class ReportKeyModelRegistry : IReportKeyModelRegistry
{
    private static readonly IReadOnlyDictionary<string, Type> ModelTypesByReportKey =
        new Dictionary<string, Type>(StringComparer.Ordinal)
        {
            [GetGbCattleDeathsQuery.ExpectedKey] = typeof(MiDeathSummary),
            [GetGbCattleRegistrationsQuery.ExpectedKey] = typeof(MiBirthSummary),
            [GetGbCattleImportsQuery.ExpectedKey] = typeof(MiImportSummary),
        };

    public bool TryGetModelType(string reportKey, out Type? modelType)
        => ModelTypesByReportKey.TryGetValue(reportKey, out modelType);
}