using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class CommercialAiRecoveryEngineService
{
    private const double ClientReadyThreshold = 0.84;
    private const double OperatorReadyThreshold = 0.68;

    public void Build(AiAssetRecoveryReport report)
    {
        report.CommercialRecoveryDecisions.Clear();
        report.CommercialRecoveryPackages.Clear();
        report.CommercialRecoveryRisks.Clear();

        if (report.Fingerprints.Count == 0)
        {
            report.CommercialReadinessScore = 100;
            report.CommercialReadinessLabel = "No missing assets";
            report.CommercialExecutiveSummary = "No missing assets were detected. Commercial AI Recovery Engine is ready for the next route scan.";
            return;
        }

        var bestCandidateByMissing = report.Candidates
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.OrderByDescending(c => c.Confidence).FirstOrDefault(), StringComparer.OrdinalIgnoreCase);

        var autoByMissing = report.AutoRecommendations
            .GroupBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.OrderByDescending(c => c.Confidence).FirstOrDefault(), StringComparer.OrdinalIgnoreCase);

        foreach (var fingerprint in report.Fingerprints)
        {
            bestCandidateByMissing.TryGetValue(fingerprint.MissingAsset, out var candidate);
            autoByMissing.TryGetValue(fingerprint.MissingAsset, out var auto);
            report.CommercialRecoveryDecisions.Add(BuildDecision(fingerprint, candidate, auto));
        }

        RankDecisions(report);
        BuildPackagePlans(report);
        BuildRiskRegister(report);
        FinalizeCommercialReport(report);
    }

    private static AiCommercialRecoveryDecision BuildDecision(AiAssetFingerprint fingerprint, AiAssetCandidate? candidate, AiAutoRecoveryRecommendation? auto)
    {
        var candidateScore = candidate?.Confidence ?? 0;
        var autoScore = auto?.Confidence ?? 0;
        var confidence = candidate is null && auto is null
            ? 0
            : Clamp(candidateScore * 0.44 + autoScore * 0.56);

        var origin = auto?.RecommendedOrigin;
        if (string.IsNullOrWhiteSpace(origin))
        {
            origin = candidate?.OriginHint;
        }
        if (string.IsNullOrWhiteSpace(origin))
        {
            origin = BuildPackageName(fingerprint.Provider, fingerprint.Product);
        }

        var risk = DetermineRisk(confidence, candidate, auto);
        var businessValue = DetermineBusinessValue(confidence, fingerprint.SemanticType);
        var decision = confidence >= ClientReadyThreshold
            ? "Client-ready recovery"
            : confidence >= OperatorReadyThreshold
                ? "Operator approval"
                : "Knowledge required";

        return new AiCommercialRecoveryDecision
        {
            MissingAsset = fingerprint.MissingAsset,
            Provider = fingerprint.Provider,
            Product = fingerprint.Product,
            SemanticType = fingerprint.SemanticType,
            RecommendedOrigin = origin ?? string.Empty,
            CommercialDecision = decision,
            BusinessValue = businessValue,
            SafetyRisk = risk,
            Confidence = Math.Round(confidence, 4),
            Evidence = BuildEvidence(candidate, auto),
            ClientMessage = BuildClientMessage(decision, origin ?? string.Empty),
            OperatorInstruction = BuildOperatorInstruction(decision, origin ?? string.Empty, fingerprint.Blueprint)
        };
    }

    private static void RankDecisions(AiAssetRecoveryReport report)
    {
        var ranked = report.CommercialRecoveryDecisions
            .OrderByDescending(x => x.Confidence)
            .ThenBy(x => x.SafetyRisk, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.RecommendedOrigin, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.MissingAsset, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.CommercialRecoveryDecisions.Clear();
        for (var i = 0; i < ranked.Count; i++)
        {
            ranked[i].Rank = i + 1;
            report.CommercialRecoveryDecisions.Add(ranked[i]);
        }
    }

    private static void BuildPackagePlans(AiAssetRecoveryReport report)
    {
        var plans = report.CommercialRecoveryDecisions
            .GroupBy(x => x.RecommendedOrigin, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var avg = group.Average(x => x.Confidence);
                var ready = group.Count(x => x.CommercialDecision == "Client-ready recovery");
                var review = group.Count(x => x.CommercialDecision == "Operator approval");
                var blocked = group.Count(x => x.CommercialDecision == "Knowledge required");
                var packageRisk = blocked > 0 ? "High" : review > 0 ? "Medium" : "Low";
                var stage = avg >= ClientReadyThreshold && blocked == 0 ? "Ready for guarded workflow" : avg >= OperatorReadyThreshold ? "Review before recovery" : "Enrich knowledge base";

                return new AiCommercialRecoveryPackagePlan
                {
                    PackageName = group.Key,
                    AffectedAssets = group.Count(),
                    ReadyCount = ready,
                    ReviewCount = review,
                    BlockedCount = blocked,
                    AverageConfidence = Math.Round(avg, 4),
                    PackageRisk = packageRisk,
                    CommercialStage = stage,
                    RecommendedWorkflow = BuildWorkflow(stage, group.Key),
                    ClientReportText = BuildPackageClientText(group.Key, ready, review, blocked, avg)
                };
            })
            .OrderByDescending(x => x.AverageConfidence)
            .ThenByDescending(x => x.AffectedAssets)
            .ThenBy(x => x.PackageName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < plans.Count; i++)
        {
            plans[i].Order = i + 1;
            report.CommercialRecoveryPackages.Add(plans[i]);
        }
    }

    private static void BuildRiskRegister(AiAssetRecoveryReport report)
    {
        AddRisk(report, "False-positive recovery", report.CommercialRecoveryDecisions.Count(x => x.SafetyRisk == "High"), "High", "Keep high-risk assets in manual search until a stronger local or imported knowledge rule exists.");
        AddRisk(report, "Package ambiguity", report.CommercialRecoveryPackages.Count(x => x.ReviewCount > 0), "Medium", "Verify one representative blueprint per package before batch recovery.");
        AddRisk(report, "Weak knowledge coverage", report.NoCandidateCount, "Medium", "Import community knowledge or scan a larger Assets library before final client handoff.");
        AddRisk(report, "Client report confidence", report.CommercialRecoveryDecisions.Count(x => x.CommercialDecision == "Client-ready recovery"), "Low", "Use client-ready decisions in the commercial report and keep review/manual items separated.");
    }

    private static void AddRisk(AiAssetRecoveryReport report, string risk, int affected, string severity, string mitigation)
    {
        if (affected <= 0 && severity != "Low")
        {
            return;
        }

        report.CommercialRecoveryRisks.Add(new AiCommercialRecoveryRiskItem
        {
            Risk = risk,
            AffectedAssets = Math.Max(0, affected),
            Severity = affected == 0 ? "Low" : severity,
            Mitigation = mitigation,
            Status = affected == 0 ? "Controlled" : "Action required"
        });
    }

    private static void FinalizeCommercialReport(AiAssetRecoveryReport report)
    {
        report.CommercialDecisionCount = report.CommercialRecoveryDecisions.Count;
        report.ClientReadyRecoveryCount = report.CommercialRecoveryDecisions.Count(x => x.CommercialDecision == "Client-ready recovery");
        report.OperatorApprovalRecoveryCount = report.CommercialRecoveryDecisions.Count(x => x.CommercialDecision == "Operator approval");
        report.KnowledgeRequiredRecoveryCount = report.CommercialRecoveryDecisions.Count(x => x.CommercialDecision == "Knowledge required");
        report.CommercialPackagePlanCount = report.CommercialRecoveryPackages.Count;

        var weighted = report.ClientReadyRecoveryCount * 100 + report.OperatorApprovalRecoveryCount * 70 + report.KnowledgeRequiredRecoveryCount * 30;
        report.CommercialReadinessScore = report.CommercialDecisionCount == 0 ? 100 : (int)Math.Round((double)weighted / report.CommercialDecisionCount);
        report.CommercialReadinessLabel = report.CommercialReadinessScore >= 82 ? "Commercial AI ready" : report.CommercialReadinessScore >= 58 ? "Commercial review required" : "Knowledge base required";
        report.CommercialExecutiveSummary = $"RC12.6 Commercial AI Recovery Engine prepared {report.CommercialDecisionCount:N0} asset-level commercial decisions, {report.CommercialPackagePlanCount:N0} package recovery plans and {report.CommercialRecoveryRisks.Count:N0} risk controls. Client-ready: {report.ClientReadyRecoveryCount:N0}; operator approval: {report.OperatorApprovalRecoveryCount:N0}; knowledge required: {report.KnowledgeRequiredRecoveryCount:N0}. Commercial readiness score: {report.CommercialReadinessScore:N0}/100.";
    }

    private static string DetermineRisk(double confidence, AiAssetCandidate? candidate, AiAutoRecoveryRecommendation? auto)
    {
        if (confidence >= ClientReadyThreshold && candidate is not null && auto is not null) return "Low";
        if (confidence >= OperatorReadyThreshold) return "Medium";
        return "High";
    }

    private static string DetermineBusinessValue(double confidence, string semanticType)
    {
        if (confidence >= ClientReadyThreshold) return "High commercial value";
        if (confidence >= OperatorReadyThreshold) return "Recoverable after review";
        return "Requires paid knowledge enrichment";
    }

    private static string BuildEvidence(AiAssetCandidate? candidate, AiAutoRecoveryRecommendation? auto)
    {
        var parts = new List<string>();
        if (candidate is not null) parts.Add($"candidate {candidate.ConfidencePercent:N1}%: {candidate.Evidence}");
        if (auto is not null) parts.Add($"auto {auto.ConfidencePercent:N1}%: {auto.SourceLayer}; {auto.Evidence}");
        return parts.Count == 0 ? "No commercial-grade evidence yet." : string.Join("; ", parts);
    }

    private static string BuildClientMessage(string decision, string origin)
    {
        if (decision == "Client-ready recovery") return "The missing asset origin is identified with commercial-grade confidence: " + origin + ".";
        if (decision == "Operator approval") return "The likely origin is known, but one manual verification is required before recovery: " + origin + ".";
        return "The asset requires additional knowledge base data or original package verification before safe recovery.";
    }

    private static string BuildOperatorInstruction(string decision, string origin, string blueprint)
    {
        if (decision == "Client-ready recovery") return "Create backup, verify integrity guard, then recover from " + origin + ".";
        if (decision == "Operator approval") return "Open " + origin + " and compare representative blueprint path: " + blueprint + ".";
        return "Search original documentation/package for blueprint: " + blueprint + ".";
    }

    private static string BuildWorkflow(string stage, string packageName)
    {
        if (stage == "Ready for guarded workflow") return "Backup -> integrity guard -> recover package group -> validate route.";
        if (stage == "Review before recovery") return "Review sample from " + packageName + " -> promote confirmed items -> guarded batch recovery.";
        return "Import knowledge or install original package for " + packageName + " before recovery.";
    }

    private static string BuildPackageClientText(string packageName, int ready, int review, int blocked, double avg) =>
        $"{packageName}: {ready:N0} ready, {review:N0} review, {blocked:N0} knowledge-required assets; average confidence {avg * 100:N1}%.";

    private static string BuildPackageName(string provider, string product) =>
        string.IsNullOrWhiteSpace(product) ? provider : provider + " / " + product;

    private static double Clamp(double value) => Math.Max(0, Math.Min(1, value));
}
