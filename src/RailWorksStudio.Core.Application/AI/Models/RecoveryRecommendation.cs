namespace RailWorksStudio.Core.Application.AI.Models;
public class RecoveryRecommendation
{
    public string AssetPath { get; set; } = string.Empty;
    public string RecommendedSource { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string Reason { get; set; } = string.Empty;
}
