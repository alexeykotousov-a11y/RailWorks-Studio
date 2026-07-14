using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC25.1 internal knowledge base model. It is intentionally read-only from the point of view of
/// existing RC21-RC24 recovery engines: the service observes summaries and converts them into
/// knowledge entries without changing recovery algorithms or touching Train Simulator files.
/// </summary>
public sealed class RecoveryKnowledgeBase
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public string RoutePath { get; set; } = string.Empty;
    public List<RecoveryKnowledgeProblem> Problems { get; } = new();
    public List<RecoveryKnowledgeResolution> Resolutions { get; } = new();
    public List<RecoveryKnowledgeSource> Sources { get; } = new();

    public int ProblemCount => Problems.Count;
    public int ResolutionCount => Resolutions.Count;
    public int SuccessfulResolutionCount => Resolutions.Count(x => x.IsSuccessful);
    public int ManualReviewCount => Problems.Count(x => x.Priority.Equals("Manual review", StringComparison.OrdinalIgnoreCase) || x.Status.Contains("review", StringComparison.OrdinalIgnoreCase));
    public double AverageConfidence => Resolutions.Count == 0 ? 0 : Resolutions.Average(x => x.Confidence.Score);
    public string Summary => BuildSummary();

    public static RecoveryKnowledgeBase Empty { get; } = new()
    {
        RoutePath = string.Empty
    };

    private string BuildSummary()
    {
        if (ProblemCount == 0)
        {
            return "RC25.1 Recovery Knowledge Base is ready and waiting for RC21-RC24 recovery results.";
        }

        return $"RC25.1 Recovery Knowledge Base captured {ProblemCount:N0} problem(s), {ResolutionCount:N0} resolution record(s), average confidence {AverageConfidence:P0}.";
    }
}

public sealed class RecoveryKnowledgeProblem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string ProblemType { get; set; } = "Missing asset";
    public string AssetIdentity { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Blueprint { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public string Status { get; set; } = "Observed";
    public string Description { get; set; } = string.Empty;
    public string DisplayTitle => string.IsNullOrWhiteSpace(AssetIdentity) ? ProblemType : ProblemType + " • " + AssetIdentity;
}

public sealed class RecoveryKnowledgeResolution
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ProblemId { get; set; } = string.Empty;
    public string ResolutionType { get; set; } = "Candidate";
    public string SuggestedProvider { get; set; } = string.Empty;
    public string SuggestedProduct { get; set; } = string.Empty;
    public string SuggestedBlueprint { get; set; } = string.Empty;
    public string SuggestedPath { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public bool IsSuccessful { get; set; }
    public RecoveryKnowledgeConfidence Confidence { get; set; } = RecoveryKnowledgeConfidence.Unknown;
    public string SourceId { get; set; } = string.Empty;
    public string DisplayTitle => ResolutionType + " • " + Confidence.Label + " • " + Action;
}

public sealed class RecoveryKnowledgeConfidence
{
    public double Score { get; set; }
    public string Label { get; set; } = "Unknown";
    public string Reason { get; set; } = string.Empty;

    public static RecoveryKnowledgeConfidence Unknown { get; } = new()
    {
        Score = 0,
        Label = "Unknown",
        Reason = "No confidence evidence has been captured yet."
    };

    public static RecoveryKnowledgeConfidence FromScore(double score, string reason)
    {
        var normalized = Math.Max(0, Math.Min(1, score));
        return new RecoveryKnowledgeConfidence
        {
            Score = normalized,
            Label = normalized >= 0.85 ? "High" : normalized >= 0.65 ? "Medium" : normalized > 0 ? "Low" : "Unknown",
            Reason = string.IsNullOrWhiteSpace(reason) ? "Confidence imported from recovery result." : reason.Trim()
        };
    }
}

public sealed class RecoveryKnowledgeSource
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;
    public string Module { get; set; } = string.Empty;
    public string RoutePath { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string VersionTag { get; set; } = "RC25.1";
    public string DisplayTitle => VersionTag + " • " + Module;
}

public sealed class RecoveryKnowledgeBaseService
{
    public RecoveryKnowledgeBase BuildFromRecoveryResults(
        MissingAssetResolutionSummary? missingAssetResolution,
        CommercialResolutionWorkspaceSummary? commercialResolutionWorkspace,
        ResolutionValidationSummary? resolutionValidation,
        AssetResolutionCommercialFreezeSummary? commercialFreeze)
    {
        var knowledgeBase = new RecoveryKnowledgeBase
        {
            GeneratedAtUtc = DateTime.UtcNow,
            RoutePath = FirstNonEmpty(
                commercialFreeze?.RoutePath,
                resolutionValidation?.RoutePath,
                commercialResolutionWorkspace?.RoutePath,
                missingAssetResolution?.RoutePath)
        };

        var missingSource = AddSource(knowledgeBase, "RC24.1 Missing Asset Resolution Engine", knowledgeBase.RoutePath, missingAssetResolution?.Summary);
        var workspaceSource = AddSource(knowledgeBase, "RC24.5 Commercial Resolution Workspace", knowledgeBase.RoutePath, commercialResolutionWorkspace?.Summary);
        var validationSource = AddSource(knowledgeBase, "RC24.7 Resolution Validation", knowledgeBase.RoutePath, resolutionValidation?.Summary);
        AddSource(knowledgeBase, "RC24.8 Asset Resolution Commercial Freeze", knowledgeBase.RoutePath, commercialFreeze?.ExecutiveSummary);

        ImportMissingAssetResolution(knowledgeBase, missingAssetResolution, missingSource.Id);
        ImportCommercialWorkspace(knowledgeBase, commercialResolutionWorkspace, workspaceSource.Id);
        ImportResolutionValidation(knowledgeBase, resolutionValidation, validationSource.Id);

        return knowledgeBase;
    }

    public RecoveryKnowledgeBase BuildFromCommercialFreeze(AssetResolutionCommercialFreezeSummary? commercialFreeze)
    {
        return BuildFromRecoveryResults(null, null, null, commercialFreeze);
    }

    private static void ImportMissingAssetResolution(RecoveryKnowledgeBase knowledgeBase, MissingAssetResolutionSummary? summary, string sourceId)
    {
        if (summary is null) return;

        foreach (var item in summary.Items)
        {
            var problem = AddProblem(
                knowledgeBase,
                item.MissingAsset,
                item.Provider,
                item.Product,
                item.Blueprint,
                item.SourceFile,
                item.Priority,
                item.ResolutionMode,
                "Missing asset observed by RC24.1.");

            knowledgeBase.Resolutions.Add(new RecoveryKnowledgeResolution
            {
                ProblemId = problem.Id,
                ResolutionType = item.ResolutionMode,
                SuggestedProvider = item.SuggestedProvider,
                SuggestedProduct = item.SuggestedProduct,
                SuggestedBlueprint = item.SuggestedBlueprint,
                SuggestedPath = item.SuggestedPath,
                Action = item.OperatorAction,
                Evidence = item.Reason,
                IsSuccessful = item.Confidence >= 0.65 && !item.ResolutionMode.Contains("unresolved", StringComparison.OrdinalIgnoreCase),
                Confidence = RecoveryKnowledgeConfidence.FromScore(item.Confidence, item.Reason),
                SourceId = sourceId
            });
        }
    }

    private static void ImportCommercialWorkspace(RecoveryKnowledgeBase knowledgeBase, CommercialResolutionWorkspaceSummary? summary, string sourceId)
    {
        if (summary is null) return;

        foreach (var row in summary.BlueprintRows)
        {
            var problem = AddProblem(
                knowledgeBase,
                row.MissingAsset,
                row.MissingProvider,
                row.MissingProduct,
                row.MissingBlueprint,
                row.SourceFile,
                row.Priority,
                row.ResolutionMode,
                "Commercial workspace blueprint row captured by RC24.5.");

            knowledgeBase.Resolutions.Add(new RecoveryKnowledgeResolution
            {
                ProblemId = problem.Id,
                ResolutionType = row.CandidateLevel,
                SuggestedProvider = row.SuggestedProvider,
                SuggestedProduct = row.SuggestedProduct,
                SuggestedBlueprint = row.SuggestedBlueprint,
                SuggestedPath = row.SuggestedPath,
                Action = row.OperatorAction,
                Evidence = row.WorkspaceStatus,
                IsSuccessful = row.CandidateScore >= 0.70 && !row.WorkspaceStatus.Contains("blocked", StringComparison.OrdinalIgnoreCase),
                Confidence = RecoveryKnowledgeConfidence.FromScore(row.CandidateScore, row.WorkspaceStatus),
                SourceId = sourceId
            });
        }
    }

    private static void ImportResolutionValidation(RecoveryKnowledgeBase knowledgeBase, ResolutionValidationSummary? summary, string sourceId)
    {
        if (summary is null) return;

        foreach (var operation in summary.OperationValidations)
        {
            var problem = AddProblem(
                knowledgeBase,
                BuildAssetIdentity(operation.MissingProvider, operation.MissingProduct, operation.MissingBlueprint),
                operation.MissingProvider,
                operation.MissingProduct,
                operation.MissingBlueprint,
                string.Empty,
                operation.Priority,
                operation.ValidationStatus,
                "Validated recovery operation captured by RC24.7.");

            knowledgeBase.Resolutions.Add(new RecoveryKnowledgeResolution
            {
                ProblemId = problem.Id,
                ResolutionType = operation.OperationKind,
                SuggestedProvider = operation.SuggestedProvider,
                SuggestedProduct = operation.SuggestedProduct,
                SuggestedBlueprint = operation.SuggestedBlueprint,
                Action = operation.RequiredAction,
                Evidence = operation.ValidationReason,
                IsSuccessful = operation.ValidationStatus.Contains("validated", StringComparison.OrdinalIgnoreCase) || operation.ValidationScore >= 80,
                Confidence = RecoveryKnowledgeConfidence.FromScore(operation.ValidationScore / 100.0, operation.ValidationReason),
                SourceId = sourceId
            });
        }
    }

    private static RecoveryKnowledgeProblem AddProblem(
        RecoveryKnowledgeBase knowledgeBase,
        string assetIdentity,
        string provider,
        string product,
        string blueprint,
        string sourceFile,
        string priority,
        string status,
        string description)
    {
        var normalizedIdentity = string.IsNullOrWhiteSpace(assetIdentity) ? BuildAssetIdentity(provider, product, blueprint) : assetIdentity.Trim();
        var existing = knowledgeBase.Problems.FirstOrDefault(x => x.AssetIdentity.Equals(normalizedIdentity, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            return existing;
        }

        var problem = new RecoveryKnowledgeProblem
        {
            AssetIdentity = normalizedIdentity,
            Provider = provider ?? string.Empty,
            Product = product ?? string.Empty,
            Blueprint = blueprint ?? string.Empty,
            SourceFile = sourceFile ?? string.Empty,
            Priority = string.IsNullOrWhiteSpace(priority) ? "Normal" : priority.Trim(),
            Status = string.IsNullOrWhiteSpace(status) ? "Observed" : status.Trim(),
            Description = description
        };

        knowledgeBase.Problems.Add(problem);
        return problem;
    }

    private static RecoveryKnowledgeSource AddSource(RecoveryKnowledgeBase knowledgeBase, string module, string routePath, string? summary)
    {
        var source = new RecoveryKnowledgeSource
        {
            Module = module,
            RoutePath = routePath,
            Summary = string.IsNullOrWhiteSpace(summary) ? module + " did not provide a summary." : summary.Trim()
        };

        knowledgeBase.Sources.Add(source);
        return source;
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        }

        return string.Empty;
    }

    private static string BuildAssetIdentity(string? provider, string? product, string? blueprint)
    {
        var parts = new[] { provider, product, blueprint }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim().Replace('/', '\\'));

        return string.Join("|", parts);
    }
}

public sealed class RecoveryKnowledgeBaseViewState
{
    public RecoveryKnowledgeBase KnowledgeBase { get; set; } = RecoveryKnowledgeBase.Empty;
    public List<RecoveryKnowledgeProblem> Problems { get; } = new();
    public List<RecoveryKnowledgeResolution> Resolutions { get; } = new();
    public List<RecoveryKnowledgeSource> Sources { get; } = new();
    public string Summary => KnowledgeBase.Summary;
    public int ProblemCount => KnowledgeBase.ProblemCount;
    public int ResolutionCount => KnowledgeBase.ResolutionCount;
    public double AverageConfidence => KnowledgeBase.AverageConfidence;
}
