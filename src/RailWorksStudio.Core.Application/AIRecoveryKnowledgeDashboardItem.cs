namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeDashboardItem
{
    public string MissingAssetPath { get; set; } = string.Empty;
    public string ResolvedAssetPath { get; set; } = string.Empty;
    public string SourceProvider { get; set; } = string.Empty;
    public string RouteName { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; }
    public bool WasSuccessful { get; set; }
    public int UsageCount { get; set; }
    public DateTime LearnedAtUtc { get; set; }

    public string Status => WasSuccessful ? "SUCCESS" : "FAILED";
    public string ConfidenceText => $"{ConfidenceScore:0.0}%";
}
