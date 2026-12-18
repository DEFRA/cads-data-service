using Cads.Cds.SystemAdmin.Application.Teardown.Jobs;

namespace Cads.Cds.SystemAdmin.Application.Teardown.Channels;

public interface ITeardownJobQueue
{
    bool TryEnqueue(string groupKey);

    IAsyncEnumerable<TeardownJob> ReadAllAsync(CancellationToken cancellationToken);
}