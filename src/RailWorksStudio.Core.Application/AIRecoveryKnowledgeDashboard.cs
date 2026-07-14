namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeDashboard
{
    public int TotalRecords { get; set; }
    public int SuccessfulRecords { get; set; }
    public int FailedRecords { get; set; }
    public double AverageConfidence { get; set; }
    public double SuccessRatePercent { get; set; }
    public string MostUsedProvider { get; set; } = string.Empty;
    public IReadOnlyList<AIRecoveryKnowledgeDashboardItem> TopKnownFixes { get; set; } = Array.Empty<AIRecoveryKnowledgeDashboardItem>();
    public IReadOnlyList<string> FrequentMissingAssets { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> BestProviders { get; set; } = Array.Empty<string>();

    public string SummaryText =>
        $"Knowledge records: {TotalRecords}; Success: {SuccessfulRecords}; Failed: {FailedRecords}; Avg confidence: {AverageConfidence:0.0}%; Success rate: {SuccessRatePercent:0.0}%; Best provider: {MostUsedProvider}";
}
