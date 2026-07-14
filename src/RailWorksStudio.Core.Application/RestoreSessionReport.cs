using System;

namespace RailWorksStudio.Core.Application
{
    public class RestoreSessionReport
    {
        public int ProcessedCount { get; set; }
        public int RestoredCount { get; set; }
        public int ManualReviewCount { get; set; }
        public DateTime CompletedAt { get; set; }
    }
}
