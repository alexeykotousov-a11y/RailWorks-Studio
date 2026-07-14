namespace RailWorksStudio.Core.Application
{
    public class RestoreLiveEvent
    {
        public string AssetName { get; set; } = string.Empty;
        public string Stage { get; set; } = "Waiting";
        public double Confidence { get; set; }
        public bool Completed { get; set; }
    }
}
