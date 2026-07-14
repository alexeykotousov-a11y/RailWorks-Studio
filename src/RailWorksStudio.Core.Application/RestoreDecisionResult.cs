namespace RailWorksStudio.Core.Application
{
    public class RestoreDecisionResult
    {
        public string Asset { get; set; } = string.Empty;
        public double Confidence { get; set; }
        public bool AutoRestore { get; set; }
    }
}
