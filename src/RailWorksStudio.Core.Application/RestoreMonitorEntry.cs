namespace RailWorksStudio.Core.Application;

public class RestoreMonitorEntry
{
    public string AssetPath { get; set; } = string.Empty;
    public string Status { get; set; } = "WAITING";
    public double ConfidenceScore { get; set; }
}
