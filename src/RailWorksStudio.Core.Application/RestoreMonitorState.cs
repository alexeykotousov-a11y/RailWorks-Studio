namespace RailWorksStudio.Core.Application;

public class RestoreMonitorState
{
    public int TotalAssets { get; set; }
    public int CompletedAssets { get; set; }
    public string CurrentAsset { get; set; } = string.Empty;
    public string CurrentStatus { get; set; } = "IDLE";
    public double ProgressPercent { get; set; }
}
