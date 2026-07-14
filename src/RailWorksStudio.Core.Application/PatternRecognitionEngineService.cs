using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class PatternRecognitionEngineService
{
    private const double StrongPatternThreshold = 0.78;
    private const double ReviewPatternThreshold = 0.58;

    public void Build(AiAssetRecoveryReport report)
    {
        report.Patterns.Clear();
        report.PatternActions.Clear();

        if (report.Fingerprints.Count == 0)
        {
            return;
        }

        BuildProviderProductPatterns(report);
        BuildSemanticTypePatterns(report);
        BuildFolderSignaturePatterns(report);
        BuildCandidateOriginPatterns(report);
        RankPatterns(report);
        BuildActions(report);
    }

    private static void BuildProviderProductPatterns(AiAssetRecoveryReport report)
    {
        var patterns = report.Fingerprints
            .GroupBy(x => BuildPackageName(x.Provider, x.Product), StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() >= 2)
            .Select(group =>
            {
                var samples = group.Select(x => x.Blueprint).Distinct(StringComparer.OrdinalIgnoreCase).Take(5).ToList();
                var dominantType = Dominant(group.Select(x => x.SemanticType));
                var confidence = Clamp(0.42 + Math.Min(0.34, group.Count() * 0.035) + TypeConcentrationBonus(group.Select(x => x.SemanticType)));
                return new AiAssetPattern
                {
                    Rank = 0,
                    PatternKind = "Provider/Product cluster",
                    PatternKey = group.Key,
                    Provider = group.First().Provider,
                    Product = group.First().Product,
                    SemanticType = dominantType,
                    MissingCount = group.Count(),
                    CandidateCount = CountCandidates(report, group.Select(x => x.MissingAsset)),
                    Confidence = confidence,
                    Strength = ToStrength(confidence),
                    Evidence = $"{group.Count():N0} missing assets share the same provider/product signature.",
                    SampleAssets = string.Join("; ", samples),
                    RecommendedAction = confidence >= StrongPatternThreshold
                        ? "Treat as probable package-level origin and prioritize exact package installation."
                        : "Use as reviewable package evidence before automated recovery."
                };
            });

        report.Patterns.AddRange(patterns);
    }

    private static void BuildSemanticTypePatterns(AiAssetRecoveryReport report)
    {
        var patterns = report.Fingerprints
            .GroupBy(x => x.SemanticType, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() >= 3)
            .Select(group =>
            {
                var confidence = Clamp(0.36 + Math.Min(0.25, group.Count() * 0.025) + ProviderConcentrationBonus(group.Select(x => x.Provider)));
                return new AiAssetPattern
                {
                    PatternKind = "Semantic type cluster",
                    PatternKey = group.Key,
                    Provider = Dominant(group.Select(x => x.Provider)),
                    Product = Dominant(group.Select(x => x.Product)),
                    SemanticType = group.Key,
                    MissingCount = group.Count(),
                    CandidateCount = CountCandidates(report, group.Select(x => x.MissingAsset)),
                    Confidence = confidence,
                    Strength = ToStrength(confidence),
                    Evidence = $"{group.Count():N0} missing assets belong to semantic type {group.Key}.",
                    SampleAssets = string.Join("; ", group.Select(x => x.Blueprint).Distinct(StringComparer.OrdinalIgnoreCase).Take(5)),
                    RecommendedAction = "Use this pattern to decide whether the recovery is route scenery, rolling stock, track network or signal related."
                };
            });

        report.Patterns.AddRange(patterns);
    }

    private static void BuildFolderSignaturePatterns(AiAssetRecoveryReport report)
    {
        var patterns = report.Fingerprints
            .Where(x => !string.IsNullOrWhiteSpace(x.FolderSignature))
            .GroupBy(x => NormalizePatternKey(x.FolderSignature), StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() >= 2)
            .Select(group =>
            {
                var confidence = Clamp(0.50 + Math.Min(0.30, group.Count() * 0.04) + TypeConcentrationBonus(group.Select(x => x.SemanticType)));
                return new AiAssetPattern
                {
                    PatternKind = "Blueprint folder pattern",
                    PatternKey = group.Key,
                    Provider = Dominant(group.Select(x => x.Provider)),
                    Product = Dominant(group.Select(x => x.Product)),
                    SemanticType = Dominant(group.Select(x => x.SemanticType)),
                    MissingCount = group.Count(),
                    CandidateCount = CountCandidates(report, group.Select(x => x.MissingAsset)),
                    Confidence = confidence,
                    Strength = ToStrength(confidence),
                    Evidence = "Missing assets share the same blueprint folder structure.",
                    SampleAssets = string.Join("; ", group.Select(x => x.Blueprint).Distinct(StringComparer.OrdinalIgnoreCase).Take(5)),
                    RecommendedAction = confidence >= StrongPatternThreshold
                        ? "Promote as a strong local folder-origin rule after review."
                        : "Compare this folder pattern with installed Assets packages."
                };
            });

        report.Patterns.AddRange(patterns);
    }

    private static void BuildCandidateOriginPatterns(AiAssetRecoveryReport report)
    {
        var bestCandidates = report.Candidates
            .Where(x => x.Rank == 1 && x.Confidence >= ReviewPatternThreshold)
            .GroupBy(x => x.PackageName, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() >= 2)
            .Select(group =>
            {
                var average = group.Average(x => x.Confidence);
                var confidence = Clamp(average + Math.Min(0.12, group.Count() * 0.015));
                return new AiAssetPattern
                {
                    PatternKind = "Candidate origin pattern",
                    PatternKey = group.Key,
                    Provider = group.First().Provider,
                    Product = group.First().Product,
                    SemanticType = Dominant(group.Select(x => x.Type)),
                    MissingCount = group.Select(x => x.MissingAsset).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    CandidateCount = group.Count(),
                    Confidence = confidence,
                    Strength = ToStrength(confidence),
                    Evidence = $"Top-ranked candidates repeatedly point to {group.Key}.",
                    SampleAssets = string.Join("; ", group.Select(x => x.Blueprint).Distinct(StringComparer.OrdinalIgnoreCase).Take(5)),
                    RecommendedAction = confidence >= StrongPatternThreshold
                        ? "Use as high-confidence origin evidence in the recovery workflow."
                        : "Keep as review candidate and verify against route documentation."
                };
            });

        report.Patterns.AddRange(bestCandidates);
    }

    private static void RankPatterns(AiAssetRecoveryReport report)
    {
        var ranked = report.Patterns
            .GroupBy(x => x.PatternKind + "|" + x.PatternKey, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.OrderByDescending(p => p.Confidence).First())
            .OrderByDescending(x => x.Confidence)
            .ThenByDescending(x => x.MissingCount)
            .ThenBy(x => x.PatternKind, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.Patterns.Clear();
        for (var i = 0; i < ranked.Count; i++)
        {
            ranked[i].Rank = i + 1;
            report.Patterns.Add(ranked[i]);
        }
    }

    private static void BuildActions(AiAssetRecoveryReport report)
    {
        var strong = report.Patterns.Where(x => x.Confidence >= StrongPatternThreshold).ToList();
        var review = report.Patterns.Where(x => x.Confidence >= ReviewPatternThreshold && x.Confidence < StrongPatternThreshold).ToList();
        var weak = report.Patterns.Where(x => x.Confidence < ReviewPatternThreshold).ToList();

        report.PatternActions.Add(new AiPatternAction
        {
            Priority = strong.Count > 0 ? "High" : "Normal",
            Scope = "Trusted pattern promotion",
            Action = strong.Count > 0
                ? "Review strong patterns and promote confirmed origins to trusted recovery knowledge."
                : "No strong patterns yet; increase local package evidence before promotion.",
            AffectedAssets = strong.Sum(x => x.MissingCount),
            Confidence = strong.Count == 0 ? 0 : Math.Round(strong.Average(x => x.Confidence) * 100, 1),
            SafetyLevel = strong.Count > 0 ? "Safe after review" : "Manual review",
            Reason = $"Strong patterns detected: {strong.Count:N0}."
        });

        report.PatternActions.Add(new AiPatternAction
        {
            Priority = review.Count > 0 ? "Review" : "Low",
            Scope = "Package evidence expansion",
            Action = "Use review patterns to decide which provider/product packages should be installed, indexed or documented next.",
            AffectedAssets = review.Sum(x => x.MissingCount),
            Confidence = review.Count == 0 ? 0 : Math.Round(review.Average(x => x.Confidence) * 100, 1),
            SafetyLevel = "Review before use",
            Reason = $"Reviewable patterns detected: {review.Count:N0}."
        });

        if (weak.Count > 0)
        {
            report.PatternActions.Add(new AiPatternAction
            {
                Priority = "Manual",
                Scope = "Weak pattern training",
                Action = "Do not auto-apply weak patterns. Add original package evidence or scan a richer Assets library.",
                AffectedAssets = weak.Sum(x => x.MissingCount),
                Confidence = Math.Round(weak.Average(x => x.Confidence) * 100, 1),
                SafetyLevel = "Manual review",
                Reason = $"Weak patterns detected: {weak.Count:N0}."
            });
        }
    }

    private static int CountCandidates(AiAssetRecoveryReport report, IEnumerable<string> missingAssets)
    {
        var keys = missingAssets.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return report.Candidates.Count(x => keys.Contains(x.MissingAsset));
    }

    private static string Dominant(IEnumerable<string> values) =>
        values
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .GroupBy(x => x.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count())
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Key)
            .FirstOrDefault() ?? "Unknown";

    private static double TypeConcentrationBonus(IEnumerable<string> values) => ConcentrationBonus(values, 0.14);

    private static double ProviderConcentrationBonus(IEnumerable<string> values) => ConcentrationBonus(values, 0.12);

    private static double ConcentrationBonus(IEnumerable<string> values, double maxBonus)
    {
        var list = values.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        if (list.Count == 0) return 0;
        var dominant = list.GroupBy(x => x.Trim(), StringComparer.OrdinalIgnoreCase).Max(x => x.Count());
        return maxBonus * dominant / list.Count;
    }

    private static string NormalizePatternKey(string value)
    {
        var tokens = Tokenize(value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
        var result = string.Join(" ", tokens);
        return string.IsNullOrWhiteSpace(result) ? "unknown" : result;
    }

    private static IEnumerable<string> Tokenize(string value)
    {
        var token = new List<char>();
        foreach (var c in (value ?? string.Empty).ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
            {
                token.Add(c);
            }
            else if (token.Count > 1)
            {
                yield return new string(token.ToArray());
                token.Clear();
            }
            else
            {
                token.Clear();
            }
        }

        if (token.Count > 1)
        {
            yield return new string(token.ToArray());
        }
    }

    private static string BuildPackageName(string provider, string product) =>
        string.IsNullOrWhiteSpace(product) ? provider : provider + " / " + product;

    private static double Clamp(double value) => Math.Max(0, Math.Min(1, value));

    private static string ToStrength(double confidence) =>
        confidence >= StrongPatternThreshold ? "Strong" : confidence >= ReviewPatternThreshold ? "Review" : "Weak";
}
