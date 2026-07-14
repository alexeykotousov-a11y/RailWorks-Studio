namespace RailWorksStudio.Core.Application.AI.Learning;

public class AIRecoveryLearningRecord
{
    public string AssetPath { get; set; } = string.Empty;
    public string SelectedStrategy { get; set; } = string.Empty;
    public bool Success { get; set; }
    public double ConfidenceBefore { get; set; }
    public double ConfidenceAfter { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
}
