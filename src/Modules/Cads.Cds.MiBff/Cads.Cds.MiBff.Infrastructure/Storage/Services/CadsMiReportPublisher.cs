using Cads.Cds.MiBff.Application.Reports.Storage;

namespace Cads.Cds.MiBff.Infrastructure.Storage.Services;

public class CadsMiReportPublisher(IReportFileStore reportFileStore) : ICadsMiReportPublisher
{
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public async Task<ReportDownloadLink> PublishXlsxAsync(
        string reportKey, Guid jobId, MemoryStream xlsxContent, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportKey);
        ArgumentNullException.ThrowIfNull(xlsxContent);

        var key = ReportStorageKeys.Xlsx(reportKey, jobId);

        if (!await reportFileStore.ExistsAsync(key, cancellationToken))
        {
            xlsxContent.Position = 0;
            await reportFileStore.SaveAsync(key, xlsxContent, XlsxContentType, cancellationToken);
        }

        return reportFileStore.GetDownloadLink(key);
    }

    public Task DeleteXlsxAsync(string reportKey, Guid jobId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportKey);

        return reportFileStore.DeleteAsync(ReportStorageKeys.Xlsx(reportKey, jobId), cancellationToken);
    }
}