using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class SimilarAssetMatchingEngineService
{
    private const double StrongThreshold = 0.78;
    private const double ReviewThreshold = 0.58;

    public void Build(AiAssetRecoveryReport report)
    {
        report.SimilarMatchGroups.Clear();
        report.SimilarMatchMembers.Clear();

        if (report.Fingerprints.Count == 0)
        {
            return;
        }

        var groups = report.Fingerprints
            .GroupBy(BuildMatchKey, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() >= 2)
            .Select(group => BuildGroup(report, group.Key, group.ToList()))
            .Where(x => x.MemberCount >= 2)
            .OrderByDescending(x => x.SimilarityScore)
            .ThenByDescending(x => x.MissingCount)
            .ThenBy(x => x.PackageName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < groups.Count; i++)
        {
            groups[i].Rank = i + 1;
            report.SimilarMatchGroups.Add(groups[i]);

            var members = report.Fingerprints
                .Where(x => string.Equals(BuildMatchKey(x), groups[i].MatchKey, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
                .Select(x => BuildMember(groups[i], x))
                .ToList();

            foreach (var member in members)
            {
                report.SimilarMatchMembers.Add(member);
            }
        }

        BuildCrossPackageFileNameGroups(report);
        RankMembers(report);
    }

    private static AiSimilarAssetMatchGroup BuildGroup(AiAssetRecoveryReport report, string key, List<AiAssetFingerprint> assets)
    {
        var provider = Dominant(assets.Select(x => x.Provider));
        var product = Dominant(assets.Select(x => x.Product));
        var semanticType = Dominant(assets.Select(x => x.SemanticType));
        var sharedFolder = Dominant(assets.Select(x => x.FolderSignature));
        var candidateSupport = CountStrongCandidates(report, assets.Select(x => x.MissingAsset));
        var typeBonus = ConcentrationBonus(assets.Select(x => x.SemanticType), 0.12);
        var packageBonus = ConcentrationBonus(assets.Select(x => BuildPackageName(x.Provider, x.Product)), 0.16);
        var folderBonus = string.IsNullOrWhiteSpace(sharedFolder) ? 0 : 0.10;
        var candidateBonus = assets.Count == 0 ? 0 : Math.Min(0.12, candidateSupport * 0.03);
        var volumeBonus = Math.Min(0.18, assets.Count * 0.025);
        var score = Clamp(0.36 + volumeBonus + typeBonus + packageBonus + folderBonus + candidateBonus);

        return new AiSimilarAssetMatchGroup
        {
            MatchKey = key,
            PackageName = BuildPackageName(provider, product),
            Provider = provider,
            Product = product,
            SemanticType = semanticType,
            MissingCount = assets.Select(x => x.MissingAsset).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            MemberCount = assets.Count,
            SimilarityScore = Math.Round(score, 4),
            Strength = ToStrength(score),
            SharedEvidence = BuildEvidence(assets, candidateSupport, sharedFolder),
            SampleAssets = string.Join("; ", assets.Select(x => x.Blueprint).Distinct(StringComparer.OrdinalIgnoreCase).Take(5)),
            RecommendedAction = score >= StrongThreshold
                ? "Recover these assets as one similar-origin cluster; verify one representative asset and apply the same origin decision to the group."
                : "Use this cluster as review evidence before package installation or manual mapping."
        };
    }

    private static void BuildCrossPackageFileNameGroups(AiAssetRecoveryReport report)
    {
        var existingKeys = report.SimilarMatchGroups.Select(x => x.MatchKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var groups = report.Fingerprints
            .Where(x => !string.IsNullOrWhiteSpace(x.FileName))
            .GroupBy(x => Normalize(x.SemanticType) + "|file|" + Normalize(x.FileName), StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() >= 2 && !existingKeys.Contains(x.Key))
            .Select(group => BuildGroup(report, group.Key, group.ToList()))
            .Where(x => x.SimilarityScore >= ReviewThreshold)
            .OrderByDescending(x => x.SimilarityScore)
            .ThenByDescending(x => x.MissingCount)
            .ToList();

        foreach (var group in groups)
        {
            group.Rank = report.SimilarMatchGroups.Count + 1;
            group.RecommendedAction = "Similar file names were detected across missing assets; verify whether they come from the same rolling stock, scenery or track package.";
            report.SimilarMatchGroups.Add(group);

            foreach (var member in report.Fingerprints.Where(x => string.Equals(Normalize(x.SemanticType) + "|file|" + Normalize(x.FileName), group.MatchKey, StringComparison.OrdinalIgnoreCase)))
            {
                report.SimilarMatchMembers.Add(BuildMember(group, member));
            }
        }
    }

    private static AiSimilarAssetMember BuildMember(AiSimilarAssetMatchGroup group, AiAssetFingerprint fingerprint)
    {
        var score = Clamp(group.SimilarityScore + (string.Equals(group.SemanticType, fingerprint.SemanticType, StringComparison.OrdinalIgnoreCase) ? 0.04 : 0));
        return new AiSimilarAssetMember
        {
            GroupRank = group.Rank,
            MatchKey = group.MatchKey,
            MissingAsset = fingerprint.MissingAsset,
            Blueprint = fingerprint.Blueprint,
            SemanticType = fingerprint.SemanticType,
            FileName = fingerprint.FileName,
            FolderSignature = fingerprint.FolderSignature,
            SimilarityScore = Math.Round(score, 4),
            Evidence = "Shared package/type/folder/file signature with similar missing assets."
        };
    }

    private static void RankMembers(AiAssetRecoveryReport report)
    {
        var rankByKey = report.SimilarMatchGroups.ToDictionary(x => x.MatchKey, x => x.Rank, StringComparer.OrdinalIgnoreCase);
        foreach (var member in report.SimilarMatchMembers)
        {
            if (rankByKey.TryGetValue(member.MatchKey, out var rank))
            {
                member.GroupRank = rank;
            }
        }
    }

    private static string BuildMatchKey(AiAssetFingerprint fingerprint)
    {
        var package = Normalize(BuildPackageName(fingerprint.Provider, fingerprint.Product));
        var semanticType = Normalize(fingerprint.SemanticType);
        var folder = Normalize(fingerprint.FolderSignature);
        if (string.IsNullOrWhiteSpace(folder))
        {
            folder = Normalize(Path.GetDirectoryName(fingerprint.Blueprint) ?? string.Empty);
        }

        return package + "|" + semanticType + "|" + folder;
    }

    private static int CountStrongCandidates(AiAssetRecoveryReport report, IEnumerable<string> missingAssets)
    {
        var keys = missingAssets.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return report.Candidates.Count(x => keys.Contains(x.MissingAsset) && x.Confidence >= ReviewThreshold);
    }

    private static string BuildEvidence(List<AiAssetFingerprint> assets, int candidateSupport, string sharedFolder)
    {
        var parts = new List<string>
        {
            $"{assets.Count:N0} missing assets share a recoverable similarity signature",
            $"dominant type: {Dominant(assets.Select(x => x.SemanticType))}"
        };

        if (!string.IsNullOrWhiteSpace(sharedFolder))
        {
            parts.Add("shared folder signature detected");
        }

        if (candidateSupport > 0)
        {
            parts.Add($"{candidateSupport:N0} assets have reviewable candidate support");
        }

        return string.Join("; ", parts) + ".";
    }

    private static string Dominant(IEnumerable<string> values) =>
        values
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .GroupBy(x => x.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count())
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Key)
            .FirstOrDefault() ?? "Unknown";

    private static double ConcentrationBonus(IEnumerable<string> values, double maxBonus)
    {
        var list = values.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        if (list.Count == 0)
        {
            return 0;
        }

        var dominant = list.GroupBy(x => x.Trim(), StringComparer.OrdinalIgnoreCase).Max(x => x.Count());
        return maxBonus * dominant / list.Count;
    }

    private static string BuildPackageName(string provider, string product) =>
        string.IsNullOrWhiteSpace(product) ? provider : provider + " / " + product;

    private static string Normalize(string value)
    {
        var token = new List<char>();
        foreach (var c in (value ?? string.Empty).ToLowerInvariant())
        {
            token.Add(char.IsLetterOrDigit(c) ? c : '_');
        }

        var result = new string(token.ToArray()).Trim('_');
        while (result.Contains("__", StringComparison.Ordinal))
        {
            result = result.Replace("__", "_", StringComparison.Ordinal);
        }

        return string.IsNullOrWhiteSpace(result) ? "unknown" : result;
    }

    private static double Clamp(double value) => Math.Max(0, Math.Min(1, value));

    private static string ToStrength(double confidence) =>
        confidence >= StrongThreshold ? "Strong" : confidence >= ReviewThreshold ? "Review" : "Weak";
}
