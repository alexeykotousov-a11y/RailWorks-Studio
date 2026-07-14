using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class AiRecoveryValidationAuditService
{
    private const double ValidatedThreshold = 0.88;
    private const double ReviewThreshold = 0.72;

    public void Build(AiAssetRecoveryReport report)
    {
        report.ValidationResults.Clear();
        report.ValidationAuditLog.Clear();
        report.ExplainabilityReport.Clear();

        if (report.CommercialRecoveryDecisions.Count == 0)
        {
            FinalizeValidation(report);
            return;
        }

        var fingerprints = report.Fingerprints
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        var bestCandidate = report.Candidates
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.OrderByDescending(c => c.Confidence).FirstOrDefault(), StringComparer.OrdinalIgnoreCase);

        var bestPattern = report.Patterns
            .GroupBy(x => BuildPatternLookupKey(x.Provider, x.Product, x.SemanticType), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.OrderByDescending(p => p.Confidence).FirstOrDefault(), StringComparer.OrdinalIgnoreCase);

        var bestSimilarity = report.SimilarMatchGroups
            .GroupBy(x => BuildPatternLookupKey(x.Provider, x.Product, x.SemanticType), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.OrderByDescending(g => g.SimilarityScore).FirstOrDefault(), StringComparer.OrdinalIgnoreCase);

        var ranked = report.CommercialRecoveryDecisions
            .OrderByDescending(x => x.Confidence)
            .ThenBy(x => x.SafetyRisk, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < ranked.Count; i++)
        {
            var decision = ranked[i];
            fingerprints.TryGetValue(decision.MissingAsset, out var fingerprint);
            bestCandidate.TryGetValue(decision.MissingAsset, out var candidate);

            var lookup = BuildPatternLookupKey(decision.Provider, decision.Product, decision.SemanticType);
            bestPattern.TryGetValue(lookup, out var pattern);
            bestSimilarity.TryGetValue(lookup, out var similar);

            var validation = BuildValidation(i + 1, decision, fingerprint, candidate, pattern, similar);
            report.ValidationResults.Add(validation);
            report.ValidationAuditLog.Add(BuildAudit(validation));
            report.ExplainabilityReport.Add(BuildExplainability(validation, decision, fingerprint, candidate, pattern, similar));
        }

        FinalizeValidation(report);
    }

    private static AiRecoveryValidationResult BuildValidation(
        int rank,
        AiCommercialRecoveryDecision decision,
        AiAssetFingerprint? fingerprint,
        AiAssetCandidate? candidate,
        AiAssetPattern? pattern,
        AiSimilarAssetMatchGroup? similar)
    {
        var provider = MatchState(decision.Provider, candidate?.Provider ?? fingerprint?.Provider);
        var product = MatchState(decision.Product, candidate?.Product ?? fingerprint?.Product);
        var blueprint = candidate is null ? "No candidate" : ScoreState(Similarity(fingerprint?.Blueprint ?? string.Empty, candidate.Blueprint));
        var recoveryKey = fingerprint is null ? "Missing fingerprint" : (string.IsNullOrWhiteSpace(fingerprint.RecoveryKey) ? "Weak" : "Matched");
        var path = candidate is null ? "Manual" : ScoreState(PathStructureScore(fingerprint?.Blueprint ?? string.Empty, candidate.Blueprint));

        var providerScore = provider == "Matched" ? 1.0 : provider == "Compatible" ? 0.78 : 0.35;
        var productScore = product == "Matched" ? 1.0 : product == "Compatible" ? 0.76 : 0.34;
        var blueprintScore = candidate is null ? 0.35 : Similarity(fingerprint?.Blueprint ?? string.Empty, candidate.Blueprint);
        var pathScore = candidate is null ? 0.35 : PathStructureScore(fingerprint?.Blueprint ?? string.Empty, candidate.Blueprint);
        var patternScore = pattern?.Confidence ?? 0.55;
        var similarScore = similar?.SimilarityScore ?? 0.55;
        var commercialScore = decision.Confidence;

        var score = Clamp(
            providerScore * 0.16 +
            productScore * 0.14 +
            blueprintScore * 0.18 +
            pathScore * 0.12 +
            patternScore * 0.14 +
            similarScore * 0.10 +
            commercialScore * 0.16);

        var level = score >= ValidatedThreshold ? "Validated" : score >= ReviewThreshold ? "Review Required" : "Rejected";
        var protection = score >= ValidatedThreshold && decision.SafetyRisk != "High" ? "Trusted" : score >= ReviewThreshold ? "Review" : "Blocked";
        var finalDecision = protection == "Trusted" ? "Approved for guarded recovery" : protection == "Review" ? "Operator approval required" : "Blocked by false-positive protection";

        return new AiRecoveryValidationResult
        {
            Rank = rank,
            MissingAsset = decision.MissingAsset,
            RecommendedOrigin = decision.RecommendedOrigin,
            CommercialConfidence = Math.Round(decision.Confidence, 4),
            ValidationScore = Math.Round(score, 4),
            ValidationLevel = level,
            ProtectionLevel = protection,
            FinalDecision = finalDecision,
            ProviderCheck = provider,
            ProductCheck = product,
            BlueprintCheck = blueprint,
            RecoveryKeyCheck = recoveryKey,
            PathStructureCheck = path,
            Explanation = BuildShortExplanation(level, provider, product, blueprint, path, pattern, similar, decision),
            OperatorAction = BuildOperatorAction(protection, decision.RecommendedOrigin)
        };
    }

    private static AiRecoveryAuditEntry BuildAudit(AiRecoveryValidationResult result)
    {
        return new AiRecoveryAuditEntry
        {
            Order = result.Rank,
            MissingAsset = result.MissingAsset,
            RecommendedOrigin = result.RecommendedOrigin,
            Decision = result.FinalDecision,
            Confidence = result.CommercialConfidence,
            ValidationScore = result.ValidationScore,
            ProtectionLevel = result.ProtectionLevel,
            Explanation = result.Explanation
        };
    }

    private static AiRecoveryExplainabilityItem BuildExplainability(
        AiRecoveryValidationResult validation,
        AiCommercialRecoveryDecision decision,
        AiAssetFingerprint? fingerprint,
        AiAssetCandidate? candidate,
        AiAssetPattern? pattern,
        AiSimilarAssetMatchGroup? similar)
    {
        return new AiRecoveryExplainabilityItem
        {
            Rank = validation.Rank,
            MissingAsset = validation.MissingAsset,
            DecisionChain = "Scan -> AI fingerprint -> Knowledge -> Pattern -> Similarity -> Auto recommendation -> Commercial AI -> Validation -> Audit",
            PatternEvidence = pattern is null ? "No strong pattern evidence found." : $"{pattern.PatternKind}: {pattern.Strength}, {pattern.ConfidencePercent:N1}% confidence, {pattern.Evidence}",
            KnowledgeEvidence = fingerprint is null ? "No fingerprint available." : $"RecoveryKey {fingerprint.RecoveryKey}; semantic type {fingerprint.SemanticType}; package {fingerprint.Provider}/{fingerprint.Product}.",
            SimilarityEvidence = similar is null ? "No similar recovery cluster available." : $"Cluster {similar.MatchKey}: {similar.SimilarityPercent:N1}% similarity across {similar.MemberCount:N0} members.",
            CommercialEvidence = $"Commercial decision: {decision.CommercialDecision}; risk {decision.SafetyRisk}; confidence {decision.ConfidencePercent:N1}%; evidence: {decision.Evidence}",
            ValidationEvidence = $"Provider {validation.ProviderCheck}; Product {validation.ProductCheck}; Blueprint {validation.BlueprintCheck}; Path {validation.PathStructureCheck}; final score {validation.ValidationScorePercent:N1}%.",
            FinalExplanation = validation.Explanation
        };
    }

    private static void FinalizeValidation(AiAssetRecoveryReport report)
    {
        report.ValidationDecisionCount = report.ValidationResults.Count;
        report.ValidatedRecoveryCount = report.ValidationResults.Count(x => x.ProtectionLevel == "Trusted");
        report.ValidationReviewRequiredCount = report.ValidationResults.Count(x => x.ProtectionLevel == "Review");
        report.ValidationBlockedCount = report.ValidationResults.Count(x => x.ProtectionLevel == "Blocked");
        report.TrustedRecoveryPercent = report.ValidationDecisionCount == 0 ? 100 : (int)Math.Round(report.ValidatedRecoveryCount * 100.0 / report.ValidationDecisionCount);
        report.AverageValidationScore = report.ValidationDecisionCount == 0 ? 100 : (int)Math.Round(report.ValidationResults.Average(x => x.ValidationScore) * 100.0);
        report.ValidationReadinessLabel = report.AverageValidationScore >= 88 ? "Validation ready" : report.AverageValidationScore >= 72 ? "Validation review required" : "Recovery blocked until knowledge improves";
        report.ValidationAuditSummary = $"RC12.7 Validation & Audit checked {report.ValidationDecisionCount:N0} commercial AI decisions. Trusted: {report.ValidatedRecoveryCount:N0}; review: {report.ValidationReviewRequiredCount:N0}; blocked: {report.ValidationBlockedCount:N0}. Average validation score: {report.AverageValidationScore:N0}/100.";
    }

    private static string BuildShortExplanation(string level, string provider, string product, string blueprint, string path, AiAssetPattern? pattern, AiSimilarAssetMatchGroup? similar, AiCommercialRecoveryDecision decision)
    {
        var patternText = pattern is null ? "pattern not confirmed" : $"pattern {pattern.Strength.ToLowerInvariant()}";
        var similarText = similar is null ? "similarity not confirmed" : $"similarity {similar.SimilarityPercent:N1}%";
        return $"{level}: provider {provider}, product {product}, blueprint {blueprint}, path {path}, {patternText}, {similarText}, commercial confidence {decision.ConfidencePercent:N1}%.";
    }

    private static string BuildOperatorAction(string protection, string origin)
    {
        if (protection == "Trusted") return $"Use guarded recovery workflow for {origin}; keep audit log with before/after route backup.";
        if (protection == "Review") return $"Manually verify one representative blueprint from {origin}, then rerun validation before recovery.";
        return $"Do not auto-recover. Enrich local/imported knowledge for {origin} or locate original package manually.";
    }

    private static string MatchState(string left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return "Unknown";
        if (string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase)) return "Matched";
        return Similarity(left, right) >= 0.72 ? "Compatible" : "Mismatch";
    }

    private static string ScoreState(double score)
    {
        if (score >= 0.88) return "Matched";
        if (score >= 0.68) return "Compatible";
        return "Weak";
    }

    private static double PathStructureScore(string left, string right)
    {
        var l = SplitPath(left);
        var r = SplitPath(right);
        if (l.Count == 0 || r.Count == 0) return 0;
        var common = l.Intersect(r, StringComparer.OrdinalIgnoreCase).Count();
        return Clamp(common / (double)Math.Max(l.Count, r.Count));
    }

    private static List<string> SplitPath(string value)
    {
        return (value ?? string.Empty)
            .Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim().ToLowerInvariant())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string BuildPatternLookupKey(string provider, string product, string semanticType)
    {
        return string.Join("|", Normalize(provider), Normalize(product), Normalize(semanticType));
    }

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }

    private static double Similarity(string a, string b)
    {
        a = Normalize(a);
        b = Normalize(b);
        if (a.Length == 0 && b.Length == 0) return 1;
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 1;

        var max = Math.Max(a.Length, b.Length);
        var distance = Levenshtein(a, b);
        return Clamp(1.0 - distance / (double)max);
    }

    private static int Levenshtein(string a, string b)
    {
        var dp = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) dp[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) dp[0, j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                dp[i, j] = Math.Min(Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1), dp[i - 1, j - 1] + cost);
            }
        }

        return dp[a.Length, b.Length];
    }

    private static double Clamp(double value)
    {
        if (value < 0) return 0;
        if (value > 1) return 1;
        return value;
    }
}
