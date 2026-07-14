namespace RailWorksStudio.Core.Application.AI.ProviderRanking;

public sealed class ProviderScore
{
    public string Provider { get; set; } = string.Empty;
    public double Score { get; set; }
    public int SuccessfulRecoveries { get; set; }
    public int FailedRecoveries { get; set; }
}
