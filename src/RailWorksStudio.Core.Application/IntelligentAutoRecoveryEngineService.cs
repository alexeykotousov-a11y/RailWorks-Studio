using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class IntelligentAutoRecoveryEngineService
{
    public void Build(AiAssetRecoveryReport report)
    {
        report.AutoRecoveryExecutionPlans.Clear();
        report.AutoRecoveryExecutionSteps.Clear();
        report.AutoRecoverySafetyEvents.Clear();

        var validations = report.ValidationResults
            .OrderBy(x => x.Rank)
            .ToList();

        if (validations.Count == 0)
        {
            Finalize(report);
            return;
        }

        var order = 1;
        foreach (var validation in validations)
        {
            var packageName = NormalizePackageName(validation.RecommendedOrigin);
            var state = BuildExecutionState(validation);
            var step = new AiAutoRecoveryExecutionStep
            {
                Order = order++,
                PackageName = packageName,
                MissingAsset = validation.MissingAsset,
                RecommendedOrigin = validation.RecommendedOrigin,
                ExecutionState = state,
                Operation = state == "Ready for guarded auto recovery" ? "Prepare guarded copy/install action" : state == "Requires operator approval" ? "Hold for manual verification" : "Do not execute",
                ValidationScore = validation.ValidationScore,
                Confidence = validation.CommercialConfidence,
                GuardRail = BuildGuardRail(validation),
                DryRunResult = BuildDryRunResult(validation, state),
                AuditMessage = BuildAuditMessage(validation, state)
            };
            report.AutoRecoveryExecutionSteps.Add(step);
        }

        var groups = report.AutoRecoveryExecutionSteps
            .GroupBy(x => x.PackageName, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Count(s => s.ExecutionState == "Ready for guarded auto recovery"))
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var planOrder = 1;
        foreach (var group in groups)
        {
            var trusted = group.Count(x => x.ExecutionState == "Ready for guarded auto recovery");
            var review = group.Count(x => x.ExecutionState == "Requires operator approval");
            var blocked = group.Count(x => x.ExecutionState == "Blocked by safety guard");
            var avg = group.Average(x => x.ValidationScore);
            var mode = trusted > 0 && review == 0 && blocked == 0 ? "Guarded Auto Recovery" : trusted > 0 ? "Partial Dry Run" : "Dry Run Only";
            var safety = blocked > 0 ? "Blocked" : review > 0 ? "Review" : "Trusted";

            report.AutoRecoveryExecutionPlans.Add(new AiAutoRecoveryExecutionPlan
            {
                Order = planOrder++,
                PackageName = group.Key,
                ExecutionMode = mode,
                SafetyStatus = safety,
                TrustedActions = trusted,
                ReviewActions = review,
                BlockedActions = blocked,
                AverageValidationScore = Math.Round(avg, 4),
                BackupRequirement = "Required before any file operation",
                OperatorInstruction = BuildPlanInstruction(group.Key, trusted, review, blocked),
                ClientReadyMessage = BuildClientMessage(group.Key, trusted, review, blocked)
            });
        }

        BuildSafetyEvents(report);
        Finalize(report);
    }

    private static string BuildExecutionState(AiRecoveryValidationResult validation)
    {
        if (validation.ProtectionLevel == "Trusted" && validation.ValidationScore >= 0.88 && validation.CommercialConfidence >= 0.78)
            return "Ready for guarded auto recovery";
        if (validation.ProtectionLevel == "Review" || validation.ValidationScore >= 0.72)
            return "Requires operator approval";
        return "Blocked by safety guard";
    }

    private static string BuildGuardRail(AiRecoveryValidationResult validation)
    {
        if (validation.ProtectionLevel == "Trusted")
            return "Dry-run first, create route backup, never overwrite existing files, write audit entry.";
        if (validation.ProtectionLevel == "Review")
            return "Manual blueprint verification required before enabling guarded recovery.";
        return "Automatic recovery disabled until knowledge/validation improves.";
    }

    private static string BuildDryRunResult(AiRecoveryValidationResult validation, string state)
    {
        if (state == "Ready for guarded auto recovery")
            return $"Dry-run can prepare recovery for {validation.RecommendedOrigin}; no files are changed in RC12.8.";
        if (state == "Requires operator approval")
            return $"Dry-run holds {validation.RecommendedOrigin} for operator review.";
        return $"Dry-run blocked {validation.RecommendedOrigin} because validation score is {validation.ValidationScorePercent:N1}%.";
    }

    private static string BuildAuditMessage(AiRecoveryValidationResult validation, string state)
    {
        return $"RC12.8 Intelligent Auto Recovery classified '{validation.MissingAsset}' as '{state}' with validation {validation.ValidationScorePercent:N1}% and confidence {validation.CommercialConfidencePercent:N1}%.";
    }

    private static string BuildPlanInstruction(string packageName, int trusted, int review, int blocked)
    {
        if (trusted > 0 && review == 0 && blocked == 0)
            return $"Package {packageName}: prepare guarded recovery batch after backup confirmation.";
        if (trusted > 0)
            return $"Package {packageName}: run trusted items only; keep review/blocked items out of execution batch.";
        if (review > 0)
            return $"Package {packageName}: verify representative blueprints manually, then rerun validation.";
        return $"Package {packageName}: enrich knowledge base or locate original package manually.";
    }

    private static string BuildClientMessage(string packageName, int trusted, int review, int blocked)
    {
        return $"{packageName}: {trusted:N0} trusted recovery actions, {review:N0} require review, {blocked:N0} blocked by safety guard.";
    }

    private static void BuildSafetyEvents(AiAssetRecoveryReport report)
    {
        var order = 1;
        if (report.AutoRecoveryExecutionSteps.Any(x => x.ExecutionState == "Ready for guarded auto recovery"))
        {
            report.AutoRecoverySafetyEvents.Add(new AiAutoRecoverySafetyEvent
            {
                Order = order++,
                Severity = "Required",
                Scope = "Route backup",
                Event = "Guarded auto recovery candidates exist.",
                GuardRail = "A full route backup must exist before real file operations are enabled.",
                RequiredAction = "Create backup and keep RC12.8 in dry-run mode until operator approval."
            });
        }

        var reviewCount = report.AutoRecoveryExecutionSteps.Count(x => x.ExecutionState == "Requires operator approval");
        if (reviewCount > 0)
        {
            report.AutoRecoverySafetyEvents.Add(new AiAutoRecoverySafetyEvent
            {
                Order = order++,
                Severity = "Review",
                Scope = "Operator approval",
                Event = $"{reviewCount:N0} actions require manual verification.",
                GuardRail = "Review actions are excluded from guarded execution batches.",
                RequiredAction = "Confirm Provider/Product/Blueprint on representative assets."
            });
        }

        var blockedCount = report.AutoRecoveryExecutionSteps.Count(x => x.ExecutionState == "Blocked by safety guard");
        if (blockedCount > 0)
        {
            report.AutoRecoverySafetyEvents.Add(new AiAutoRecoverySafetyEvent
            {
                Order = order++,
                Severity = "Blocked",
                Scope = "False positive protection",
                Event = $"{blockedCount:N0} actions were blocked.",
                GuardRail = "Blocked items cannot be added to auto recovery batches.",
                RequiredAction = "Improve knowledge records or resolve source packages manually."
            });
        }
    }

    private static void Finalize(AiAssetRecoveryReport report)
    {
        report.AutoRecoveryExecutionPlanCount = report.AutoRecoveryExecutionPlans.Count;
        report.AutoRecoveryDryRunActionCount = report.AutoRecoveryExecutionSteps.Count;
        report.AutoRecoveryExecutableActionCount = report.AutoRecoveryExecutionSteps.Count(x => x.ExecutionState == "Ready for guarded auto recovery");
        report.AutoRecoverySkippedActionCount = report.AutoRecoveryExecutionSteps.Count(x => x.ExecutionState != "Ready for guarded auto recovery");
        report.AutoRecoverySafetyEventCount = report.AutoRecoverySafetyEvents.Count;
        report.AutoRecoveryReadinessScore = report.AutoRecoveryDryRunActionCount == 0 ? 100 : (int)Math.Round(report.AutoRecoveryExecutableActionCount * 100.0 / report.AutoRecoveryDryRunActionCount);
        report.AutoRecoveryReadinessLabel = report.AutoRecoveryReadinessScore >= 80 ? "Auto recovery ready" : report.AutoRecoveryReadinessScore >= 40 ? "Partial auto recovery" : "Dry-run review required";
        report.AutoRecoveryExecutionSummary = $"RC12.8 Intelligent Auto Recovery prepared {report.AutoRecoveryDryRunActionCount:N0} dry-run actions. Executable: {report.AutoRecoveryExecutableActionCount:N0}; skipped/review/blocked: {report.AutoRecoverySkippedActionCount:N0}; safety events: {report.AutoRecoverySafetyEventCount:N0}.";
        report.Version = "RC12.8";
    }

    private static string NormalizePackageName(string origin)
    {
        if (string.IsNullOrWhiteSpace(origin)) return "Unknown package";
        var trimmed = origin.Trim();
        if (trimmed.Contains('/')) return trimmed;
        if (trimmed.Contains('\\')) return trimmed.Replace('\\', '/');
        return trimmed;
    }
}
