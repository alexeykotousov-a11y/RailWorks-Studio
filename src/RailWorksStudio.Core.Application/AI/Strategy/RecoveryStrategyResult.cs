namespace RailWorksStudio.Core.Application.AI.Strategy;

public sealed class RecoveryStrategyResult
{
    public string SelectedProvider { get; set; } = string.Empty;
    public string SelectedAsset { get; set; } = string.Empty;
    public double Confidence { get; set; }
}
