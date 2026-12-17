using Cads.Cds.SystemAdmin.Application.Teardown.Contexts;

namespace Cads.Cds.SystemAdmin.Application.Teardown.Tasks;

public interface ITeardownTask
{
    Task ExecuteAsync(TeardownContext context, CancellationToken cancellationToken);
}