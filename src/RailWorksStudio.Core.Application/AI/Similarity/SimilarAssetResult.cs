namespace RailWorksStudio.Core.Application.AI.Similarity;

public class SimilarAssetResult
{
    public string AssetPath { get; set; } = string.Empty;
    public string SimilarAssetPath { get; set; } = string.Empty;
    public double SimilarityScore { get; set; }
    public string MatchReason { get; set; } = string.Empty;
}
