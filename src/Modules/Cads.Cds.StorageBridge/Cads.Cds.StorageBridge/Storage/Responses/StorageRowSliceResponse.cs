namespace Cads.Cds.StorageBridge.Storage.Responses;

public record StorageRowSliceResponse(IReadOnlyList<string> Rows, bool ReachedEnd);