using System;
using System.Collections.Generic;

namespace RailWorksStudio.Core.Application
{
    public class OneClickAiRestoreService
    {
        private readonly RestoreDecisionEngine _decisionEngine = new();

        public RestoreSessionReport Execute(IEnumerable<string> missingAssets)
        {
            var report = new RestoreSessionReport();

            foreach (var asset in missingAssets)
            {
                var decision = _decisionEngine.Decide(asset);
                report.ProcessedCount++;

                if (decision.AutoRestore)
                    report.RestoredCount++;
                else
                    report.ManualReviewCount++;
            }

            report.CompletedAt = DateTime.Now;
            return report;
        }
    }
}
