using RailWorksStudio.Core.Application.AI.ProviderRanking;
using RailWorksStudio.Core.Application.AI.Similarity;

namespace RailWorksStudio.Core.Application.AI.Strategy;

public sealed class AutomaticRestoreStrategy
{
    public RecoveryStrategyResult Build(
        IEnumerable<ProviderScore> providers,
        IEnumerable<SimilarAssetResult> similarAssets)
    {
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(similarAssets);

        var provider = providers
            .Where(x => !string.IsNullOrWhiteSpace(x.Provider))
            .OrderByDescending(x => x.Score)
            .FirstOrDefault();

        var asset = similarAssets
            .Where(x => !string.IsNullOrWhiteSpace(x.SimilarAssetPath))
            .OrderByDescending(x => x.SimilarityScore)
            .FirstOrDefault();

        return new RecoveryStrategyResult
        {
            SelectedProvider = provider?.Provider ?? "Unknown",
            SelectedAsset = asset?.SimilarAssetPath ?? "Unknown",
            Confidence = Math.Round(
                ((provider?.Score ?? 0) * 0.6) +
                ((asset?.SimilarityScore ?? 0) * 0.4), 2)
        };
    }
}
