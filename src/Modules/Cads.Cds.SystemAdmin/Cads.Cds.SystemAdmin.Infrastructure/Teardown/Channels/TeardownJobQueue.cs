using Cads.Cds.SystemAdmin.Application.Teardown.Channels;
using Cads.Cds.SystemAdmin.Application.Teardown.Jobs;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;

namespace Cads.Cds.SystemAdmin.Infrastructure.Teardown.Channels;

/// <summary>
/// In-memory queue of teardown jobs, separate from the promotion queue.
/// </summary>
public class TeardownJobQueue : ITeardownJobQueue
{
    public const int Capacity = 100;

    private readonly Channel<TeardownJob> _channel =
        Channel.CreateBounded<TeardownJob>(new BoundedChannelOptions(Capacity) { SingleReader = true });

    public bool TryEnqueue(string groupKey) => _channel.Writer.TryWrite(new TeardownJob(groupKey));

    public IAsyncEnumerable<TeardownJob> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}