using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC24.7 Resolution Validation for the Intelligent Asset Resolution Platform.
/// Validates the read-only RC24.6 One Click Recovery preparation package before any future execution layer.
/// This service does not change routes, scenarios, assets or configuration files. It only produces validation
/// gates and operator-safe decisions for classic WPF/.NET 8 UI binding.
/// </summary>
public sealed class ResolutionValidationService
{
    public ResolutionValidationSummary Build(
        OneClickRecoveryPreparationSummary preparation,
        DependencyValidationGateSummary? dependencyValidation = null,
        CommercialResolutionWorkspaceSummary? workspace = null)
    {
        if (preparation is null || preparation == OneClickRecoveryPreparationSummary.Empty)
        {
            return ResolutionValidationSummary.Empty;
        }

        var summary = new ResolutionValidationSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = NormalizeText(preparation.RoutePath),
            MissingAssetCount = preparation.MissingAssetCount,
            AutomaticOperationCount = preparation.AutomaticOperationCount,
            ManualOperationCount = preparation.ManualOperationCount,
            BlockedOperationCount = preparation.BlockedOperationCount,
            SafeOperationCount = preparation.SafeOperationCount,
            UnsafeReplacementCount = preparation.UnsafeReplacementCount,
            CommercialWorkspaceScore = preparation.CommercialWorkspaceScore,
            OneClickPreparationScore = preparation.RecoveryPreparationScore,
            DependencyValidationScore = dependencyValidation?.OverallScore ?? preparation.ValidationScore,
            GraphNodeCount = preparation.GraphNodeCount,
            GraphEdgeCount = preparation.GraphEdgeCount
        };

        AddKpis(summary, preparation, dependencyValidation, workspace);
        AddValidationGates(summary, preparation, dependencyValidation, workspace);
        AddOperationValidations(summary, preparation.BlueprintOperations, "BlueprintCandidate");
        AddOperationValidations(summary, preparation.RollingStockOperations, "RollingStockReplacement");
        AddBatchValidations(summary, preparation.PackageBatches);
        AddBlockingReasons(summary);
        AddOperatorChecklist(summary, preparation);

        summary.ValidatedOperationCount = summary.OperationValidations.Count(x => x.ValidationStatus == "Validated");
        summary.WarningOperationCount = summary.OperationValidations.Count(x => x.ValidationStatus == "Warning");
        summary.RejectedOperationCount = summary.OperationValidations.Count(x => x.ValidationStatus == "Rejected");
        summary.ValidationScore = BuildValidationScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.PrimaryAction = BuildPrimaryAction(summary);
        summary.Summary = BuildSummary(summary);

        return summary;
    }

    private static void AddKpis(
        ResolutionValidationSummary summary,
        OneClickRecoveryPreparationSummary preparation,
        DependencyValidationGateSummary? dependencyValidation,
        CommercialResolutionWorkspaceSummary? workspace)
    {
        summary.Kpis.Add(new ResolutionValidationKpi
        {
            Title = "One Click preparation",
            Value = preparation.RecoveryPreparationScore.ToString("N0") + "/100",
            Status = NormalizeText(preparation.RecoveryStatus),
            Detail = NormalizeText(preparation.Summary)
        });

        summary.Kpis.Add(new ResolutionValidationKpi
        {
            Title = "Automatic operations",
            Value = preparation.AutomaticOperationCount.ToString("N0"),
            Status = preparation.AutomaticOperationCount > 0 ? "Prepared" : "None",
            Detail = "Automatic operations must pass RC24.7 safety gates before future execution."
        });

        summary.Kpis.Add(new ResolutionValidationKpi
        {
            Title = "Blocked operations",
            Value = preparation.BlockedOperationCount.ToString("N0"),
            Status = preparation.BlockedOperationCount == 0 ? "Clear" : "Blocked",
            Detail = preparation.BlockedOperationCount == 0 ? "No RC24.6 blocked operations." : "Blocked operations prevent unattended recovery."
        });

        if (dependencyValidation is not null)
        {
            summary.Kpis.Add(new ResolutionValidationKpi
            {
                Title = "Dependency gate",
                Value = dependencyValidation.OverallScore.ToString("N0") + "/100",
                Status = NormalizeText(dependencyValidation.CommercialStatus),
                Detail = NormalizeText(dependencyValidation.Summary)
            });
        }

        if (workspace is not null)
        {
            summary.Kpis.Add(new ResolutionValidationKpi
            {
                Title = "Commercial workspace",
                Value = workspace.ReadinessScore.ToString("N0") + "/100",
                Status = NormalizeText(workspace.CommercialStatus),
                Detail = NormalizeText(workspace.PrimaryAction)
            });
        }
    }

    private static void AddValidationGates(
        ResolutionValidationSummary summary,
        OneClickRecoveryPreparationSummary preparation,
        DependencyValidationGateSummary? dependencyValidation,
        CommercialResolutionWorkspaceSummary? workspace)
    {
        AddGate(summary, "Preparation score", preparation.RecoveryPreparationScore >= 70, preparation.RecoveryPreparationScore >= 55,
            preparation.RecoveryPreparationScore,
            "RC24.6 preparation should be at least 70/100 before automatic execution can be considered.");

        AddGate(summary, "Blocked operations", preparation.BlockedOperationCount == 0, preparation.BlockedOperationCount <= 3,
            100 - Math.Min(100, preparation.BlockedOperationCount * 20),
            "No blocked operations are allowed in a future One Click execution package.");

        AddGate(summary, "Unsafe replacements", preparation.UnsafeReplacementCount == 0, false,
            100 - Math.Min(100, preparation.UnsafeReplacementCount * 35),
            "Unsafe rolling stock replacements must be removed or manually replaced.");

        AddGate(summary, "Manual approvals", preparation.ManualOperationCount <= 10, preparation.ManualOperationCount <= 40,
            100 - Math.Min(100, preparation.ManualOperationCount * 2),
            "Manual-review rows should be approved before One Click execution is enabled.");

        if (dependencyValidation is not null)
        {
            AddGate(summary, "Dependency validation", dependencyValidation.OverallScore >= 75 && dependencyValidation.BlockerCount == 0,
                dependencyValidation.OverallScore >= 60,
                dependencyValidation.OverallScore,
                "RC23 Dependency Validation Gate should be green or at least reviewable.");
        }

        if (workspace is not null)
        {
            AddGate(summary, "Commercial resolution workspace", workspace.ReadinessScore >= 75 && workspace.BlockedCount == 0,
                workspace.ReadinessScore >= 60,
                workspace.ReadinessScore,
                "RC24.5 workspace should have no blocked rows before the recovery package is executed.");
        }

        AddGate(summary, "Backup readiness", preparation.PreflightChecks.Any(x => ContainsAny(x.Title, "backup") && IsPositiveStatus(x.Status)),
            preparation.PreflightChecks.Any(x => ContainsAny(x.Detail, "backup")),
            preparation.PreflightChecks.Any(x => ContainsAny(x.Title, "backup") && IsPositiveStatus(x.Status)) ? 100 : 55,
            "Future recovery execution must require route/scenario backup before writing files.");
    }

    private static void AddOperationValidations(
        ResolutionValidationSummary summary,
        IEnumerable<OneClickRecoveryOperation> operations,
        string operationKind)
    {
        foreach (var operation in operations.OrderBy(x => x.Order).Take(700))
        {
            var safety = BuildOperationSafetyScore(operation);
            var status = BuildOperationValidationStatus(operation, safety);
            summary.OperationValidations.Add(new ResolutionOperationValidation
            {
                Order = operation.Order,
                OperationKind = NormalizeText(operation.OperationKind),
                MissingProvider = NormalizeText(operation.MissingProvider),
                MissingProduct = NormalizeText(operation.MissingProduct),
                MissingBlueprint = NormalizeBlueprint(operation.MissingBlueprint),
                SuggestedProvider = NormalizeText(operation.SuggestedProvider),
                SuggestedProduct = NormalizeText(operation.SuggestedProduct),
                SuggestedBlueprint = NormalizeBlueprint(operation.SuggestedBlueprint),
                Priority = NormalizeText(operation.Priority),
                ExecutionMode = NormalizeText(operation.ExecutionMode),
                SafetyStatus = NormalizeText(operation.SafetyStatus),
                MatchLevel = NormalizeText(operation.MatchLevel),
                MatchScore = operation.MatchScore,
                ValidationScore = safety,
                ValidationStatus = status,
                ValidationReason = BuildOperationValidationReason(operation, safety, status),
                RequiredAction = BuildOperationRequiredAction(operation, status),
                RollbackHint = NormalizeText(operation.RollbackHint)
            });
        }
    }

    private static void AddBatchValidations(ResolutionValidationSummary summary, IEnumerable<OneClickRecoveryPackageBatch> batches)
    {
        var order = 1;
        foreach (var batch in batches
            .OrderByDescending(x => x.CriticalCount)
            .ThenByDescending(x => x.MissingCount)
            .Take(160))
        {
            var score = BuildBatchValidationScore(batch);
            summary.PackageValidations.Add(new ResolutionPackageValidation
            {
                Order = order++,
                MissingProvider = NormalizeText(batch.MissingProvider),
                MissingProduct = NormalizeText(batch.MissingProduct),
                SuggestedProvider = NormalizeText(batch.SuggestedProvider),
                SuggestedProduct = NormalizeText(batch.SuggestedProduct),
                MissingCount = batch.MissingCount,
                CriticalCount = batch.CriticalCount,
                ExecutionMode = NormalizeText(batch.ExecutionMode),
                SafetyStatus = NormalizeText(batch.SafetyStatus),
                MatchLevel = NormalizeText(batch.ProviderProductMatchLevel),
                MatchScore = batch.ProviderProductMatchScore,
                ValidationScore = score,
                ValidationStatus = score >= 80 ? "Validated" : score >= 55 ? "Warning" : "Rejected",
                RequiredAction = BuildBatchRequiredAction(batch, score)
            });
        }
    }

    private static void AddBlockingReasons(ResolutionValidationSummary summary)
    {
        foreach (var gate in summary.Gates.Where(x => x.Status == "Blocked"))
        {
            summary.BlockingReasons.Add(new ResolutionBlockingReason
            {
                Source = "Gate",
                Severity = "Blocker",
                Title = gate.Title,
                Detail = gate.Detail,
                RequiredAction = "Resolve this gate before enabling future One Click Recovery execution."
            });
        }

        foreach (var operation in summary.OperationValidations.Where(x => x.ValidationStatus == "Rejected").Take(80))
        {
            summary.BlockingReasons.Add(new ResolutionBlockingReason
            {
                Source = operation.OperationKind,
                Severity = operation.Priority == "Critical" ? "Critical" : "Blocker",
                Title = operation.MissingBlueprint,
                Detail = operation.ValidationReason,
                RequiredAction = operation.RequiredAction
            });
        }
    }

    private static void AddOperatorChecklist(ResolutionValidationSummary summary, OneClickRecoveryPreparationSummary preparation)
    {
        summary.OperatorChecklist.Add(new ResolutionOperatorChecklistItem
        {
            Order = 1,
            Title = "Confirm backup requirement",
            Status = summary.Gates.Any(x => x.Title == "Backup readiness" && x.Status == "Passed") ? "Ready" : "Required",
            Detail = "Create route and scenario backup before any future execution writes files."
        });

        summary.OperatorChecklist.Add(new ResolutionOperatorChecklistItem
        {
            Order = 2,
            Title = "Review rejected operations",
            Status = summary.RejectedOperationCount == 0 ? "Clear" : "Required",
            Detail = summary.RejectedOperationCount == 0 ? "No rejected operations." : "Rejected operations must be removed from the package."
        });

        summary.OperatorChecklist.Add(new ResolutionOperatorChecklistItem
        {
            Order = 3,
            Title = "Approve manual operations",
            Status = preparation.ManualOperationCount == 0 ? "Clear" : "Manual review",
            Detail = preparation.ManualOperationCount == 0 ? "No manual operations require approval." : "Manual operations need operator approval before execution."
        });

        summary.OperatorChecklist.Add(new ResolutionOperatorChecklistItem
        {
            Order = 4,
            Title = "Run dry-run only",
            Status = "Required",
            Detail = "RC24.7 validates readiness only. Actual file edits belong to a later execution stage."
        });
    }

    private static void AddGate(ResolutionValidationSummary summary, string title, bool passed, bool warning, int score, string detail)
    {
        summary.Gates.Add(new ResolutionValidationGate
        {
            Title = title,
            Score = ClampScore(score),
            Status = passed ? "Passed" : warning ? "Warning" : "Blocked",
            Detail = detail
        });
    }

    private static int BuildOperationSafetyScore(OneClickRecoveryOperation operation)
    {
        var score = 100;
        if (operation.ExecutionMode == "Blocked") score -= 70;
        if (operation.ExecutionMode == "Manual review") score -= 18;
        if (operation.SafetyStatus == "Unsafe") score -= 80;
        if (operation.SafetyStatus == "Blocked") score -= 65;
        if (operation.SafetyStatus == "Manual review") score -= 15;
        if (operation.MatchScore < 70) score -= 20;
        if (operation.MatchScore < 50) score -= 20;
        if (string.IsNullOrWhiteSpace(operation.SuggestedBlueprint) && string.IsNullOrWhiteSpace(operation.SuggestedProvider)) score -= 35;
        if (operation.OperationKind == "RollingStockReplacement" && operation.MatchScore < 84) score -= 10;
        return ClampScore(score);
    }

    private static string BuildOperationValidationStatus(OneClickRecoveryOperation operation, int safetyScore)
    {
        if (operation.ExecutionMode == "Blocked" || operation.SafetyStatus == "Unsafe" || operation.SafetyStatus == "Blocked") return "Rejected";
        if (safetyScore >= 80 && operation.ExecutionMode == "Automatic") return "Validated";
        if (safetyScore >= 60) return "Warning";
        return "Rejected";
    }

    private static string BuildOperationValidationReason(OneClickRecoveryOperation operation, int safetyScore, string status)
    {
        if (status == "Validated") return "Operation has sufficient match score and safety status for a future dry-run package.";
        if (status == "Rejected") return "Operation is blocked, unsafe or does not have enough candidate confidence.";
        return "Operation is valid only with manual approval. Validation score: " + safetyScore.ToString("N0") + "/100.";
    }

    private static string BuildOperationRequiredAction(OneClickRecoveryOperation operation, string status)
    {
        if (status == "Validated") return "Keep operation in read-only dry-run package.";
        if (status == "Rejected") return "Remove from automatic package or replace candidate manually.";
        return NormalizeText(operation.OperatorAction);
    }

    private static int BuildBatchValidationScore(OneClickRecoveryPackageBatch batch)
    {
        var score = 100;
        if (batch.ExecutionMode == "Blocked") score -= 60;
        if (batch.ExecutionMode == "Manual review") score -= 18;
        if (batch.SafetyStatus == "Blocked") score -= 50;
        if (batch.ProviderProductMatchScore < 70) score -= 20;
        if (batch.ProviderProductMatchScore < 50) score -= 20;
        if (string.IsNullOrWhiteSpace(batch.SuggestedProvider)) score -= 20;
        if (batch.CriticalCount > 0 && batch.ProviderProductMatchScore < 80) score -= 10;
        return ClampScore(score);
    }

    private static string BuildBatchRequiredAction(OneClickRecoveryPackageBatch batch, int score)
    {
        if (score >= 80) return "Package batch may remain in the future dry-run package.";
        if (score >= 55) return "Review provider/product package before execution.";
        return "Block package batch until provider/product mapping is corrected.";
    }

    private static int BuildValidationScore(ResolutionValidationSummary summary)
    {
        var score = 100;
        score -= Math.Min(50, summary.Gates.Count(x => x.Status == "Blocked") * 12);
        score -= Math.Min(35, summary.RejectedOperationCount * 4);
        score -= Math.Min(20, summary.WarningOperationCount);
        score -= Math.Min(20, summary.PackageValidations.Count(x => x.ValidationStatus == "Rejected") * 3);
        if (summary.AutomaticOperationCount == 0 && summary.MissingAssetCount > 0) score -= 10;
        return ClampScore(score);
    }

    private static string BuildCommercialStatus(ResolutionValidationSummary summary)
    {
        if (summary.BlockingReasons.Any(x => x.Severity == "Critical" || x.Severity == "Blocker")) return "Blocked";
        if (summary.ValidationScore >= 85) return "Validated for dry-run";
        if (summary.ValidationScore >= 65) return "Validated with manual review";
        return "Needs resolution work";
    }

    private static string BuildPrimaryAction(ResolutionValidationSummary summary)
    {
        if (summary.CommercialStatus == "Blocked") return "Resolve blocked gates and rejected operations before continuing to execution preparation.";
        if (summary.WarningOperationCount > 0) return "Approve warning operations manually before enabling One Click execution.";
        return "Proceed to RC24.8 Commercial Freeze or a future read-only dry-run execution package.";
    }

    private static string BuildSummary(ResolutionValidationSummary summary)
    {
        return "RC24.7 validated " + summary.ValidatedOperationCount.ToString("N0")
            + " operations, marked " + summary.WarningOperationCount.ToString("N0")
            + " for review and rejected " + summary.RejectedOperationCount.ToString("N0")
            + ". Status: " + summary.CommercialStatus + ".";
    }

    private static bool IsPositiveStatus(string? value)
    {
        var normalized = NormalizeText(value).ToLowerInvariant();
        return normalized.Contains("ready") || normalized.Contains("clear") || normalized.Contains("passed") || normalized.Contains("prepared");
    }

    private static bool ContainsAny(string? value, string token)
    {
        return NormalizeText(value).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static int ClampScore(int value) => Math.Max(0, Math.Min(100, value));
    private static string NormalizeText(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    private static string NormalizeBlueprint(string? value) => NormalizeText(value).Replace('/', '\\');
}

public sealed class ResolutionValidationSummary
{
    public static ResolutionValidationSummary Empty { get; } = new()
    {
        CommercialStatus = "Waiting for One Click Recovery Preparation",
        PrimaryAction = "Run RC24.6 before validating resolution readiness.",
        Summary = "RC24.7 Resolution Validation has no input data yet."
    };

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public int MissingAssetCount { get; set; }
    public int AutomaticOperationCount { get; set; }
    public int ManualOperationCount { get; set; }
    public int BlockedOperationCount { get; set; }
    public int SafeOperationCount { get; set; }
    public int UnsafeReplacementCount { get; set; }
    public int CommercialWorkspaceScore { get; set; }
    public int OneClickPreparationScore { get; set; }
    public int DependencyValidationScore { get; set; }
    public int GraphNodeCount { get; set; }
    public int GraphEdgeCount { get; set; }
    public int ValidatedOperationCount { get; set; }
    public int WarningOperationCount { get; set; }
    public int RejectedOperationCount { get; set; }
    public int ValidationScore { get; set; }
    public string CommercialStatus { get; set; } = string.Empty;
    public string PrimaryAction { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public List<ResolutionValidationKpi> Kpis { get; } = new();
    public List<ResolutionValidationGate> Gates { get; } = new();
    public List<ResolutionOperationValidation> OperationValidations { get; } = new();
    public List<ResolutionPackageValidation> PackageValidations { get; } = new();
    public List<ResolutionBlockingReason> BlockingReasons { get; } = new();
    public List<ResolutionOperatorChecklistItem> OperatorChecklist { get; } = new();
}

public sealed class ResolutionValidationKpi
{
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}

public sealed class ResolutionValidationGate
{
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Score { get; set; }
    public string Detail { get; set; } = string.Empty;
    public string DisplayTitle => Status + " • " + Title + " • " + Score.ToString("N0") + "/100";
}

public sealed class ResolutionOperationValidation
{
    public int Order { get; set; }
    public string OperationKind { get; set; } = string.Empty;
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string SuggestedBlueprint { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string ExecutionMode { get; set; } = string.Empty;
    public string SafetyStatus { get; set; } = string.Empty;
    public string MatchLevel { get; set; } = string.Empty;
    public double MatchScore { get; set; }
    public int ValidationScore { get; set; }
    public string ValidationStatus { get; set; } = string.Empty;
    public string ValidationReason { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
    public string RollbackHint { get; set; } = string.Empty;
    public string DisplayTitle => "#" + Order.ToString("N0") + " " + ValidationStatus + " • " + OperationKind;
}

public sealed class ResolutionPackageValidation
{
    public int Order { get; set; }
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public int MissingCount { get; set; }
    public int CriticalCount { get; set; }
    public string ExecutionMode { get; set; } = string.Empty;
    public string SafetyStatus { get; set; } = string.Empty;
    public string MatchLevel { get; set; } = string.Empty;
    public double MatchScore { get; set; }
    public int ValidationScore { get; set; }
    public string ValidationStatus { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
    public string MissingPackageName => string.IsNullOrWhiteSpace(MissingProduct) ? MissingProvider : MissingProvider + " / " + MissingProduct;
    public string SuggestedPackageName => string.IsNullOrWhiteSpace(SuggestedProduct) ? SuggestedProvider : SuggestedProvider + " / " + SuggestedProduct;
}

public sealed class ResolutionBlockingReason
{
    public string Source { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string RequiredAction { get; set; } = string.Empty;
}

public sealed class ResolutionOperatorChecklistItem
{
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
}
