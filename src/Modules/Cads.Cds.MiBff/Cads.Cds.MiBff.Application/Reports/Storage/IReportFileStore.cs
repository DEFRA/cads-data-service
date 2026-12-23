namespace Cads.Cds.MiBff.Application.Reports.Storage;

public interface IReportFileStore
{
    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    Task SaveAsync(string key, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Stream> GetAsync(string key, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Link for a caller outside the container network, such as a browser.
    /// Signed against the public endpoint when one is configured.
    /// </summary>
    ReportDownloadLink GetDownloadLink(string key);

    /// <summary>
    /// Link for a server-side caller on the same network as the storage service (for example the
    /// portal fetching the JSON itself). Never uses the browser-facing public endpoint.
    /// </summary>
    ReportDownloadLink GetInternalDownloadLink(string key);
}