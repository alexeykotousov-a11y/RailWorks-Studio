namespace RailWorksStudio.Core.Application;

public class RestoreProgressEvent
{
    public string AssetPath { get; set; } = string.Empty;
    public string Status { get; set; } = "ANALYZING";
    public int CompletedAssets { get; set; }
    public int TotalAssets { get; set; }
}
