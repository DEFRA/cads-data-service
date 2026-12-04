namespace Cads.Cds.SystemAdmin.Application.Generation.Utils;

public interface IBusinessKeysAllocator
{
    Task<IReadOnlyList<decimal>> AllocateAsync(int rowCount, CancellationToken ct = default);
}