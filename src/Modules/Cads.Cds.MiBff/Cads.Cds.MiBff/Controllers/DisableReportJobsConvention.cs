using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Cads.Cds.MiBff.Controllers;

public class DisableReportJobsConvention : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        var controller = application.Controllers.FirstOrDefault(c => c.ControllerType.AsType() == typeof(ReportsController));
        if (controller is null)
        {
            return;
        }
        var actions = controller.Actions.Where(a =>
            a.ActionName is nameof(ReportsController.RequestReport)
            or nameof(ReportsController.GetReportJobStatus)
            or nameof(ReportsController.GetReportJobFile)).ToArray();

        foreach (var action in actions ?? Array.Empty<ActionModel>())
        {
            controller.Actions.Remove(action);
        }
    }
}