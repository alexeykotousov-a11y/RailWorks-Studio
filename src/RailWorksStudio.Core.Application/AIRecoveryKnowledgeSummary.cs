namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeSummary
{
    public int TotalRecords { get; set; }
    public int SuccessfulRecords { get; set; }
    public int FailedRecords { get; set; }
    public double AverageConfidence { get; set; }
    public string MostUsedProvider { get; set; } = string.Empty;

    public double SuccessRatePercent => TotalRecords == 0 ? 0 : SuccessfulRecords * 100.0 / TotalRecords;
}
