using System;

namespace RailWorksStudio.Core.Application
{
    public class RestoreExecutionService
    {
        public RestoreExecutionDashboard Start(int items)
        {
            var dashboard = new RestoreExecutionDashboard
            {
                TotalItems = items,
                CurrentAction = "Preparing AI restore..."
            };

            dashboard.ActivityLog.Add("Restore session started");
            return dashboard;
        }

        public void CompleteItem(RestoreExecutionDashboard dashboard, bool success, string message)
        {
            dashboard.CompletedItems++;
            if (success) dashboard.SuccessfulItems++;
            else dashboard.FailedItems++;

            dashboard.CurrentAction = message;
            dashboard.ActivityLog.Add(message);

            if (dashboard.CompletedItems >= dashboard.TotalItems)
                dashboard.FinishedAt = DateTime.Now;
        }
    }
}
