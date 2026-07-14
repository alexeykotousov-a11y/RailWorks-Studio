using System;

namespace RailWorksStudio.Core.Application
{
    public class LiveAiRestoreEngineConnector
    {
        private readonly OneClickAiRestoreService _restoreService = new();
        private readonly RestoreExecutionService _executionService = new();

        public event Action<string>? StatusChanged;

        public RestoreExecutionDashboard ExecuteLive(string[] missingAssets)
        {
            var dashboard = _executionService.Start(missingAssets.Length);

            StatusChanged?.Invoke("AI restore session started");

            foreach (var asset in missingAssets)
            {
                StatusChanged?.Invoke($"Analyzing: {asset}");

                var report = _restoreService.Execute(new[] { asset });

                var success = report.RestoredCount > 0;
                _executionService.CompleteItem(
                    dashboard,
                    success,
                    success ? $"Verified: {asset}" : $"Review required: {asset}");
            }

            StatusChanged?.Invoke("AI restore session completed");
            return dashboard;
        }
    }
}
