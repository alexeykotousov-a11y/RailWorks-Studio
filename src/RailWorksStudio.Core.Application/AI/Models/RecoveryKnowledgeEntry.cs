namespace RailWorksStudio.Core.Application.AI.Models;

public class RecoveryKnowledgeEntry
{
    public string AssetPath { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public double Confidence { get; set; }
    public DateTime LastUsed { get; set; } = DateTime.UtcNow;
    public string Notes { get; set; } = string.Empty;
}
