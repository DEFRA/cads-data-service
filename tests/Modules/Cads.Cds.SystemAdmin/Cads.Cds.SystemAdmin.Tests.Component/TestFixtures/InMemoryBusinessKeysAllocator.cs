using Cads.Cds.SystemAdmin.Application.Generation.Utils;

namespace Cads.Cds.SystemAdmin.Tests.Component.TestFixtures;

public sealed class InMemoryBusinessKeysAllocator : IBusinessKeysAllocator
{
    private readonly object _lock = new();
    private decimal _lastAllocatedKey;

    public Task<IReadOnlyList<decimal>> AllocateAsync(int rowCount, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(rowCount);

        if (rowCount == 0)
        {
            return Task.FromResult<IReadOnlyList<decimal>>([]);
        }

        lock (_lock)
        {
            var keys = new decimal[rowCount];
            for (var index = 0; index < rowCount; index++)
            {
                _lastAllocatedKey++;
                keys[index] = _lastAllocatedKey;
            }

            return Task.FromResult<IReadOnlyList<decimal>>(keys);
        }
    }
}
