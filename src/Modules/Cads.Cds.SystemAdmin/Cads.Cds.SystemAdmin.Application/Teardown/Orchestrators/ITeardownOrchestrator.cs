using Cads.Cds.SystemAdmin.Application.Teardown.Jobs;

namespace Cads.Cds.SystemAdmin.Application.Teardown.Orchestrators;

public interface ITeardownOrchestrator
{
    Task ExecuteAsync(TeardownJob job, CancellationToken cancellationToken);
}