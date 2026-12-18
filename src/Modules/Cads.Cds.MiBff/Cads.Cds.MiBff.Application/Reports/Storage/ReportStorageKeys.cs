namespace Cads.Cds.MiBff.Application.Reports.Storage;

/// <summary>
/// Builds storage keys for generated reports: reports/{reportKey}/{reportJobId}/{reportKey}.{extension}.
/// </summary>
public static class ReportStorageKeys
{
    public const string Prefix = "reports";

    public static string Json(string reportKey, Guid reportJobId) => For(reportKey, reportJobId, "json");

    public static string Xlsx(string reportKey, Guid reportJobId) => For(reportKey, reportJobId, "xlsx");

    private static string For(string reportKey, Guid reportJobId, string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportKey);

        return $"{Prefix}/{reportKey}/{reportJobId}/{reportKey}.{extension}";
    }
}