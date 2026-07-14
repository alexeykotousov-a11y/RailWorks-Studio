namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeRecord
{
    public string MissingAssetPath { get; set; } = string.Empty;
    public string ResolvedAssetPath { get; set; } = string.Empty;
    public string SourceProvider { get; set; } = string.Empty;
    public string RouteName { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; }
    public bool WasSuccessful { get; set; }
    public DateTime LearnedAtUtc { get; set; } = DateTime.UtcNow;
    public int UsageCount { get; set; } = 1;
    public string Notes { get; set; } = string.Empty;
}
