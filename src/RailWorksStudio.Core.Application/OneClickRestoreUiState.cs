namespace RailWorksStudio.Core.Application;
public class OneClickRestoreUiState
{
    public bool IsRunning { get; set; }
    public int TotalFixes { get; set; }
    public int CompletedFixes { get; set; }
    public double Confidence { get; set; }
    public string Status { get; set; } = "Ready";
}
