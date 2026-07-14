using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AiAssetRecoveryCoreService
{
    private const int MaxCandidatesPerAsset = 5;
    private const double StrongThreshold = 0.78;
    private const double GoodThreshold = 0.62;
    private const double WeakThreshold = 0.46;

    private readonly PatternRecognitionEngineService _patternRecognitionEngine = new();
    private readonly SimilarAssetMatchingEngineService _similarAssetMatchingEngine = new();
    private readonly AutoRecoveryRecommendationEngineService _autoRecoveryRecommendationEngine = new();
    private readonly CommercialAiRecoveryEngineService _commercialAiRecoveryEngine = new();
    private readonly AiRecoveryValidationAuditService _aiRecoveryValidationAudit = new();
    private readonly IntelligentAutoRecoveryEngineService _intelligentAutoRecoveryEngine = new();

    public AiAssetRecoveryReport Build(IEnumerable<AssetItem> missingAssets, AssetDatabaseIndex index)
    {
        var report = new AiAssetRecoveryReport
        {
            Version = "RC12.8",
            AnalysisStatus = "Ready",
            Summary = "AI Asset Recovery Core has not found missing assets yet."
        };

        var missing = missingAssets
            .Where(x => x is not null)
            .GroupBy(BuildAssetKey, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .OrderBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var candidates = index.Entries.Values
            .DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.MissingAssetCount = missing.Count;
        report.IndexedCandidateCount = candidates.Count;

        if (missing.Count == 0)
        {
            report.AnalysisStatus = "No missing assets";
            report.ConfidenceScore = 100;
            report.Summary = "No missing assets detected. AI Recovery Core is ready for the next scan.";
            return report;
        }

        foreach (var item in missing)
        {
            var fingerprint = BuildFingerprint(item);
            report.Fingerprints.Add(fingerprint);

            var scored = candidates
                .Select(candidate => ScoreCandidate(fingerprint, candidate))
                .Where(x => x.Confidence >= WeakThreshold)
                .OrderByDescending(x => x.Confidence)
                .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Blueprint, StringComparer.OrdinalIgnoreCase)
                .Take(MaxCandidatesPerAsset)
                .ToList();

            foreach (var candidate in scored)
            {
                report.Candidates.Add(candidate);
            }
        }

        BuildOriginGroups(report);
        BuildRecoverySuggestions(report);
        BuildKnowledgeRecords(report);
        _patternRecognitionEngine.Build(report);
        _similarAssetMatchingEngine.Build(report);
        _autoRecoveryRecommendationEngine.Build(report);
        _commercialAiRecoveryEngine.Build(report);
        _aiRecoveryValidationAudit.Build(report);
        _intelligentAutoRecoveryEngine.Build(report);
        FinalizeReport(report);
        return report;
    }

    public List<AssetFixSuggestion> ToFixSuggestions(AiAssetRecoveryReport report)
    {
        return report.Candidates
            .Where(x => x.Rank == 1 && x.Confidence >= WeakThreshold)
            .OrderByDescending(x => x.Confidence)
            .Select(x => new AssetFixSuggestion
            {
                MissingAsset = x.MissingAsset,
                SuggestedAsset = BuildAssetIdentity(x.Provider, x.Product, x.Blueprint),
                Confidence = Math.Round(x.Confidence * 100, 1),
                Provider = x.Provider,
                Product = x.Product,
                Blueprint = x.Blueprint,
                Type = x.Type,
                Path = x.Path,
                Reason = "AI Recovery Core: " + x.Evidence
            })
            .ToList();
    }

    private static AiAssetFingerprint BuildFingerprint(AssetItem item)
    {
        var blueprint = NormalizePath(item.Blueprint);
        var segments = blueprint.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        var fileName = Path.GetFileNameWithoutExtension(blueprint);
        var extension = Path.GetExtension(blueprint).TrimStart('.');
        var folderTokens = segments.Length > 1 ? string.Join(" ", segments.Take(segments.Length - 1)) : string.Empty;
        var semanticType = GuessSemanticType(item.Type, blueprint);
        var tokenSource = string.Join(" ", item.Provider, item.Product, folderTokens, fileName, semanticType);

        return new AiAssetFingerprint
        {
            MissingAsset = BuildAssetIdentity(item.Provider, item.Product, blueprint),
            Provider = item.Provider.Trim(),
            Product = item.Product.Trim(),
            Blueprint = blueprint,
            Type = string.IsNullOrWhiteSpace(item.Type) ? AssetDatabaseIndex.GuessType(blueprint) : item.Type.Trim(),
            SemanticType = semanticType,
            FileName = fileName,
            Extension = extension,
            FolderSignature = folderTokens,
            TokenSignature = BuildTokenSignature(tokenSource),
            SourceFile = item.SourceFile,
            RecoveryKey = BuildRecoveryKey(item.Provider, item.Product, semanticType)
        };
    }

    private static AiAssetCandidate ScoreCandidate(AiAssetFingerprint fingerprint, AssetIndexEntry entry)
    {
        var candidateBlueprint = NormalizePath(entry.Blueprint);
        var candidateFileName = Path.GetFileNameWithoutExtension(candidateBlueprint);
        var candidateSemanticType = GuessSemanticType(entry.Type, candidateBlueprint);
        var candidateFolderSignature = BuildFolderSignature(candidateBlueprint);
        var candidateTokens = BuildTokenSignature(string.Join(" ", entry.Provider, entry.Product, candidateFolderSignature, candidateFileName, candidateSemanticType));

        var providerScore = Similarity(fingerprint.Provider, entry.Provider);
        var productScore = Similarity(fingerprint.Product, entry.Product);
        var blueprintScore = Similarity(fingerprint.Blueprint, candidateBlueprint);
        var fileScore = Similarity(fingerprint.FileName, candidateFileName);
        var typeScore = Similarity(fingerprint.SemanticType, candidateSemanticType);
        var folderScore = Similarity(fingerprint.FolderSignature, candidateFolderSignature);
        var tokenScore = Jaccard(fingerprint.TokenSignature, candidateTokens);

        var confidence =
            providerScore * 0.16 +
            productScore * 0.18 +
            blueprintScore * 0.24 +
            fileScore * 0.18 +
            typeScore * 0.10 +
            folderScore * 0.06 +
            tokenScore * 0.08;

        if (EqualsIgnoreCase(fingerprint.Provider, entry.Provider) && EqualsIgnoreCase(fingerprint.Product, entry.Product))
        {
            confidence += 0.04;
        }

        if (fingerprint.Extension.Length > 0 && fingerprint.Extension.Equals(Path.GetExtension(entry.Path).TrimStart('.'), StringComparison.OrdinalIgnoreCase))
        {
            confidence += 0.02;
        }

        confidence = Math.Min(1.0, confidence);
        var evidence = BuildEvidence(providerScore, productScore, blueprintScore, fileScore, typeScore, tokenScore);

        return new AiAssetCandidate
        {
            MissingAsset = fingerprint.MissingAsset,
            Provider = entry.Provider,
            Product = entry.Product,
            Blueprint = candidateBlueprint,
            Type = entry.Type,
            Path = entry.Path,
            Confidence = Math.Round(confidence, 4),
            ConfidenceLabel = ToConfidenceLabel(confidence),
            Evidence = evidence,
            OriginHint = BuildOriginHint(entry.Provider, entry.Product, candidateSemanticType)
        };
    }

    private static void BuildOriginGroups(AiAssetRecoveryReport report)
    {
        var groups = report.Fingerprints
            .GroupBy(x => string.Join("|", x.Provider, x.Product), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                return new AiAssetOriginGroup
                {
                    Provider = first.Provider,
                    Product = first.Product,
                MissingCount = g.Count(),
                SemanticTypes = string.Join(", ", g.Select(x => x.SemanticType).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x)),
                RecoveryPriority = g.Count() >= 10 ? "Critical" : g.Count() >= 4 ? "High" : g.Count() >= 2 ? "Normal" : "Low",
                OriginEvidence = BuildOriginEvidence(first.Provider, first.Product, g.Select(x => x.Blueprint)),
                    RecommendedAction = "Find or install package " + BuildPackageName(first.Provider, first.Product)
                };
            })
            .OrderByDescending(x => x.MissingCount)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Product, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.OriginGroups.AddRange(groups);
    }

    private static void BuildRecoverySuggestions(AiAssetRecoveryReport report)
    {
        var bestByMissing = report.Candidates
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Confidence).ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var fingerprint in report.Fingerprints)
        {
            bestByMissing.TryGetValue(fingerprint.MissingAsset, out var ranked);
            ranked ??= new List<AiAssetCandidate>();

            for (var i = 0; i < ranked.Count; i++)
            {
                ranked[i].Rank = i + 1;
            }

            var best = ranked.FirstOrDefault();
            var action = BuildRecoveryAction(fingerprint, best);
            report.Suggestions.Add(action);
        }
    }

    private static void BuildKnowledgeRecords(AiAssetRecoveryReport report)
    {
        var candidatesByMissing = report.Candidates
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);

        var records = report.Fingerprints
            .GroupBy(x => x.RecoveryKey, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var first = group.First();
                var missingKeys = group.Select(x => x.MissingAsset).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var allCandidates = missingKeys
                    .SelectMany(key => candidatesByMissing.TryGetValue(key, out var list) ? list : Enumerable.Empty<AiAssetCandidate>())
                    .ToList();
                var best = allCandidates.OrderByDescending(x => x.Confidence).FirstOrDefault();
                var sampleBlueprints = group
                    .Select(x => x.Blueprint)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(4);

                return new AiAssetKnowledgeRecord
                {
                    RecoveryKey = first.RecoveryKey,
                    Provider = first.Provider,
                    Product = first.Product,
                    SemanticType = first.SemanticType,
                    MissingCount = group.Count(),
                    CandidateCount = allCandidates.Count,
                    BestConfidence = best?.Confidence ?? 0,
                    BestCandidateOrigin = best is null ? BuildPackageName(first.Provider, first.Product) : best.OriginHint,
                    SampleBlueprints = string.Join("; ", sampleBlueprints),
                    LearningStatus = BuildLearningStatus(group.Count(), best?.Confidence ?? 0),
                    CommercialValue = BuildCommercialValue(group.Count(), first.SemanticType),
                    RecommendedKnowledgeAction = BuildKnowledgeAction(first, best)
                };
            })
            .OrderByDescending(x => x.MissingCount)
            .ThenByDescending(x => x.BestConfidence)
            .ThenBy(x => x.Provider, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.KnowledgeRecords.AddRange(records);
    }

    private static string BuildLearningStatus(int missingCount, double confidence)
    {
        if (confidence >= StrongThreshold && missingCount >= 3) return "Learned origin";
        if (confidence >= GoodThreshold) return "Candidate learned";
        if (missingCount >= 5) return "Needs package evidence";
        return "Manual training";
    }

    private static string BuildCommercialValue(int missingCount, string semanticType)
    {
        var impact = missingCount >= 10 ? "high" : missingCount >= 4 ? "medium" : "low";
        return $"{impact} value recovery pattern for {semanticType}";
    }

    private static string BuildKnowledgeAction(AiAssetFingerprint fingerprint, AiAssetCandidate? best)
    {
        if (best is null)
        {
            return "Add original package evidence to the local knowledge base before automatic recovery.";
        }

        if (best.Confidence >= StrongThreshold)
        {
            return "Promote this pattern to a trusted local recovery rule after user review.";
        }

        if (best.Confidence >= GoodThreshold)
        {
            return "Keep as reviewable knowledge and confirm against route documentation or package registry.";
        }

        return "Do not auto-apply; use this as weak evidence only.";
    }

    private static AiRecoverySuggestion BuildRecoveryAction(AiAssetFingerprint fingerprint, AiAssetCandidate? best)
    {
        if (best is null)
        {
            return new AiRecoverySuggestion
            {
                MissingAsset = fingerprint.MissingAsset,
                Priority = "Manual",
                SuggestedOrigin = BuildPackageName(fingerprint.Provider, fingerprint.Product),
                SuggestedAction = "Install the original provider/product package or add it to the local knowledge base.",
                Confidence = 0,
                SafetyLevel = "Manual review",
                Explanation = "No strong local candidate was found in the indexed Assets library."
            };
        }

        var priority = best.Confidence >= StrongThreshold ? "Strong" : best.Confidence >= GoodThreshold ? "Review" : "Weak";
        var safety = best.Confidence >= StrongThreshold ? "Safe candidate" : best.Confidence >= GoodThreshold ? "Review before use" : "Manual review";
        var action = best.Confidence >= StrongThreshold
            ? "Use as high-confidence local recovery candidate or reinstall the exact package."
            : "Review candidate manually and prefer reinstalling the original package if available.";

        return new AiRecoverySuggestion
        {
            MissingAsset = fingerprint.MissingAsset,
            Priority = priority,
            SuggestedOrigin = best.OriginHint,
            SuggestedAction = action,
            Confidence = Math.Round(best.Confidence * 100, 1),
            SafetyLevel = safety,
            Explanation = best.Evidence
        };
    }

    private static void FinalizeReport(AiAssetRecoveryReport report)
    {
        report.StrongCandidateCount = report.Candidates.Count(x => x.Rank == 1 && x.Confidence >= StrongThreshold);
        report.ReviewCandidateCount = report.Candidates.Count(x => x.Rank == 1 && x.Confidence >= GoodThreshold && x.Confidence < StrongThreshold);
        report.WeakCandidateCount = report.Candidates.Count(x => x.Rank == 1 && x.Confidence >= WeakThreshold && x.Confidence < GoodThreshold);
        report.NoCandidateCount = Math.Max(0, report.MissingAssetCount - report.StrongCandidateCount - report.ReviewCandidateCount - report.WeakCandidateCount);
        report.RecoveredOriginCount = report.OriginGroups.Count;
        report.KnowledgeRecordCount = report.KnowledgeRecords.Count;
        report.KnownOriginCount = report.KnowledgeRecords.Count(x => x.LearningStatus == "Learned origin" || x.LearningStatus == "Candidate learned");
        report.PatternCount = report.Patterns.Count;
        report.StrongPatternCount = report.Patterns.Count(x => x.Strength == "Strong");
        report.ReviewPatternCount = report.Patterns.Count(x => x.Strength == "Review");
        report.SimilarMatchGroupCount = report.SimilarMatchGroups.Count;
        report.StrongSimilarMatchCount = report.SimilarMatchGroups.Count(x => x.Strength == "Strong");
        report.ReviewSimilarMatchCount = report.SimilarMatchGroups.Count(x => x.Strength == "Review");
        report.AutoRecommendationCount = report.AutoRecommendations.Count;
        report.SafeAutoRecommendationCount = report.AutoRecommendations.Count(x => x.Priority == "Safe");
        report.ReviewAutoRecommendationCount = report.AutoRecommendations.Count(x => x.Priority == "Review");
        report.CommercialDecisionCount = report.CommercialRecoveryDecisions.Count;
        report.ClientReadyRecoveryCount = report.CommercialRecoveryDecisions.Count(x => x.CommercialDecision == "Client-ready recovery");
        report.OperatorApprovalRecoveryCount = report.CommercialRecoveryDecisions.Count(x => x.CommercialDecision == "Operator approval");
        report.KnowledgeRequiredRecoveryCount = report.CommercialRecoveryDecisions.Count(x => x.CommercialDecision == "Knowledge required");
        report.CommercialPackagePlanCount = report.CommercialRecoveryPackages.Count;

        var weighted = report.StrongCandidateCount * 100 + report.ReviewCandidateCount * 72 + report.WeakCandidateCount * 45;
        report.ConfidenceScore = report.MissingAssetCount == 0 ? 100 : (int)Math.Round((double)weighted / report.MissingAssetCount);
        report.AnalysisStatus = report.ConfidenceScore >= 75 ? "Commercial ready" : report.ConfidenceScore >= 45 ? "Review required" : "Needs knowledge base";
        report.PrimaryRecoveryAction = report.NoCandidateCount > 0
            ? "Add original packages or import a larger local Assets library before automatic recovery."
            : "Review strong candidates and proceed with guarded recovery workflow.";
        report.Summary = $"RC12.7 AI Recovery Validation & Audit analyzed {report.MissingAssetCount:N0} missing assets, identified {report.RecoveredOriginCount:N0} probable origin groups, {report.PatternCount:N0} recovery patterns, {report.SimilarMatchGroupCount:N0} similar asset groups, {report.AutoRecommendationCount:N0} recovery recommendations, {report.CommercialDecisionCount:N0} commercial decisions, {report.CommercialPackagePlanCount:N0} package plans, {report.ValidationDecisionCount:N0} validation decisions and {report.Candidates.Count:N0} ranked recovery candidates. Confidence score: {report.ConfidenceScore:N0}/100; validation score: {report.AverageValidationScore:N0}/100.";
    }

    private static string BuildEvidence(double provider, double product, double blueprint, double file, double type, double tokens)
    {
        var evidence = new List<string>();
        if (provider >= 0.92) evidence.Add("provider match"); else if (provider >= 0.70) evidence.Add("similar provider");
        if (product >= 0.92) evidence.Add("product match"); else if (product >= 0.65) evidence.Add("similar product");
        if (blueprint >= 0.82) evidence.Add("blueprint path match"); else if (blueprint >= 0.58) evidence.Add("similar blueprint path");
        if (file >= 0.82) evidence.Add("filename match"); else if (file >= 0.58) evidence.Add("similar filename");
        if (type >= 0.90) evidence.Add("same semantic type");
        if (tokens >= 0.45) evidence.Add("shared asset tokens");
        return evidence.Count == 0 ? "closest indexed asset by fingerprint" : string.Join(", ", evidence.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static string BuildOriginEvidence(string provider, string product, IEnumerable<string> blueprints)
    {
        var sample = blueprints.Take(3).Select(Path.GetFileNameWithoutExtension).Where(x => !string.IsNullOrWhiteSpace(x));
        return $"Provider/Product pattern {BuildPackageName(provider, product)} with sample blueprints: {string.Join(", ", sample)}";
    }

    private static string BuildOriginHint(string provider, string product, string semanticType) =>
        $"{BuildPackageName(provider, product)} ({semanticType})";

    private static string BuildPackageName(string provider, string product) =>
        string.IsNullOrWhiteSpace(product) ? provider : provider + " / " + product;

    private static string BuildRecoveryKey(string provider, string product, string semanticType)
    {
        var normalizedProvider = NormalizeKeyPart(provider);
        var normalizedProduct = NormalizeKeyPart(product);
        var normalizedType = NormalizeKeyPart(semanticType);

        return string.Join("|", normalizedProvider, normalizedProduct, normalizedType);
    }

    private static string NormalizeKeyPart(string value)
    {
        var tokens = Tokenize(value ?? string.Empty)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase);

        var result = string.Join("-", tokens);
        return string.IsNullOrWhiteSpace(result) ? "unknown" : result;
    }

    private static string BuildAssetKey(AssetItem item) =>
        string.Join("|", item.Provider, item.Product, NormalizePath(item.Blueprint));

    private static string BuildAssetIdentity(string provider, string product, string blueprint) =>
        $"{provider}\\{product}\\{NormalizePath(blueprint)}";

    private static string BuildFolderSignature(string blueprint)
    {
        var segments = NormalizePath(blueprint).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 1 ? string.Join(" ", segments.Take(segments.Length - 1)) : string.Empty;
    }

    private static string NormalizePath(string value) =>
        (value ?? string.Empty).Replace('/', '\\').Trim().TrimStart('\\');

    private static string GuessSemanticType(string type, string blueprint)
    {
        var source = (type + " " + blueprint).ToLowerInvariant();
        if (source.Contains("railvehicle") || source.Contains("engine") || source.Contains("wagon") || source.Contains("rollingstock")) return "RollingStock";
        if (source.Contains("track") || source.Contains("trackrule") || source.Contains("railnetwork")) return "TrackNetwork";
        if (source.Contains("signal")) return "Signal";
        if (source.Contains("scenery") || source.Contains("building") || source.Contains("loft")) return "Scenery";
        if (source.Contains("texture") || source.EndsWith(".tgpcdx")) return "Texture";
        if (source.Contains("audio") || source.Contains("sound")) return "Audio";
        if (source.Contains("scenario")) return "Scenario";
        return string.IsNullOrWhiteSpace(type) ? AssetDatabaseIndex.GuessType(blueprint) : type.Trim();
    }

    private static string BuildTokenSignature(string value)
    {
        var tokens = Tokenize(value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
        return string.Join(" ", tokens);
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

    private static double Jaccard(string left, string right)
    {
        var leftSet = Tokenize(left).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rightSet = Tokenize(right).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (leftSet.Count == 0 && rightSet.Count == 0) return 1.0;
        if (leftSet.Count == 0 || rightSet.Count == 0) return 0.0;
        var intersection = leftSet.Intersect(rightSet, StringComparer.OrdinalIgnoreCase).Count();
        var union = leftSet.Union(rightSet, StringComparer.OrdinalIgnoreCase).Count();
        return union == 0 ? 0.0 : (double)intersection / union;
    }

    private static string ToConfidenceLabel(double confidence) =>
        confidence >= StrongThreshold ? "Strong" : confidence >= GoodThreshold ? "Review" : confidence >= WeakThreshold ? "Weak" : "Rejected";

    private static bool EqualsIgnoreCase(string left, string right) =>
        string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static double Similarity(string left, string right)
    {
        left = (left ?? string.Empty).Trim().ToLowerInvariant();
        right = (right ?? string.Empty).Trim().ToLowerInvariant();

        if (left.Length == 0 && right.Length == 0) return 1.0;
        if (left.Length == 0 || right.Length == 0) return 0.0;
        if (left.Equals(right, StringComparison.Ordinal)) return 1.0;
        if (left.Contains(right, StringComparison.Ordinal) || right.Contains(left, StringComparison.Ordinal))
        {
            return Math.Max(0.72, (double)Math.Min(left.Length, right.Length) / Math.Max(left.Length, right.Length));
        }

        var distance = LevenshteinDistance(left, right);
        return Math.Max(0.0, 1.0 - ((double)distance / Math.Max(left.Length, right.Length)));
    }

    private static int LevenshteinDistance(string left, string right)
    {
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (var j = 0; j <= right.Length; j++) previous[j] = j;
        for (var i = 1; i <= left.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= right.Length; j++)
            {
                var cost = left[i - 1] == right[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[right.Length];
    }
}
