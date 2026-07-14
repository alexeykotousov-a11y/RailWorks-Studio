namespace RailWorksStudio.Core.Application;

public class RealTimeRestoreMonitorService
{
    public RestoreMonitorState State { get; } = new();

    public void Update(RestoreProgressEvent progress)
    {
        State.CurrentAsset = progress.AssetPath;
        State.CurrentStatus = progress.Status;
        State.CompletedAssets = progress.CompletedAssets;
        State.TotalAssets = progress.TotalAssets;
        State.ProgressPercent = progress.TotalAssets == 0 ? 0 : progress.CompletedAssets * 100.0 / progress.TotalAssets;
    }
}
