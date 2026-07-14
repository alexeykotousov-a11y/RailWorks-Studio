namespace RailWorksStudio.Core.Application
{
    public class RestoreExecutionDashboardViewModel
    {
        public RestoreExecutionDashboard Dashboard { get; } = new();
        public string Status =>
            $"{Dashboard.CompletedItems}/{Dashboard.TotalItems} completed";
    }
}
