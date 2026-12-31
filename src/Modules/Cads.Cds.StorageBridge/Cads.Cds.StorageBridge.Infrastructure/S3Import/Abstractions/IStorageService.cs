using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;

namespace Cads.Cds.StorageBridge.Infrastructure.S3Import.Abstractions;

public interface IStorageService<T> : IStorageReader<T>, IStorageWriter<T> where T : IStorageClient, new()
{
}