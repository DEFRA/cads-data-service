namespace Cads.Cds.MiBff.Application.Reports.Storage;

public interface IReportFileStore
{
    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Stream> GetAsync(string key, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    ReportDownloadLink GetDownloadLink(string key);
}