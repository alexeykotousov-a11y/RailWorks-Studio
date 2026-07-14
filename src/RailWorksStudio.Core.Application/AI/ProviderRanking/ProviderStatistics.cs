namespace RailWorksStudio.Core.Application.AI.ProviderRanking;

public sealed class ProviderStatistics
{
    public string Provider { get; set; } = string.Empty;
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }

    public double SuccessRate =>
        SuccessCount + FailureCount == 0
            ? 0
            : (double)SuccessCount / (SuccessCount + FailureCount) * 100;
}
