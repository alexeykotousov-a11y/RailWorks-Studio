using System;
using System.Collections.Generic;

namespace RailWorksStudio.Core.Application
{
    public class RestoreExecutionDashboard
    {
        public int TotalItems { get; set; }
        public int CompletedItems { get; set; }
        public int SuccessfulItems { get; set; }
        public int FailedItems { get; set; }
        public string CurrentAction { get; set; } = "Idle";

        public double Progress =>
            TotalItems == 0 ? 0 : (double)CompletedItems / TotalItems * 100;

        public DateTime StartedAt { get; set; } = DateTime.Now;
        public DateTime? FinishedAt { get; set; }

        public List<string> ActivityLog { get; } = new();
    }
}
