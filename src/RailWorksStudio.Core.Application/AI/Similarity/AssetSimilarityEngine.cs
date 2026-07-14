namespace RailWorksStudio.Core.Application.AI.Similarity;

public class AssetSimilarityEngine
{
    private readonly SimilarityScoreCalculator _calculator = new();

    public SimilarAssetResult FindBestMatch(string missingAsset, IEnumerable<string> availableAssets)
    {
        if (string.IsNullOrWhiteSpace(missingAsset))
        {
            return new SimilarAssetResult
            {
                MatchReason = "Missing asset path is empty"
            };
        }

        ArgumentNullException.ThrowIfNull(availableAssets);

        var best = availableAssets
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => new SimilarAssetResult
            {
                AssetPath = missingAsset,
                SimilarAssetPath = x,
                SimilarityScore = _calculator.Calculate(missingAsset, x),
                MatchReason = "Path and asset name similarity analysis"
            })
            .OrderByDescending(x => x.SimilarityScore)
            .FirstOrDefault();

        return best ?? new SimilarAssetResult
        {
            AssetPath = missingAsset,
            MatchReason = "No similar assets found"
        };
    }
}
