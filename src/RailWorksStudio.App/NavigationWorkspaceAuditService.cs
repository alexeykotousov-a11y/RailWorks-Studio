using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC30.2 Release Readiness Audit - Navigation & Workspace Audit.
/// Validates the commercial workspace registry, navigation history behavior,
/// workspace readiness contracts and safe activation rules without changing
/// existing business logic.
/// </summary>
public sealed class NavigationWorkspaceAuditService
{
    private static readonly string[] RequiredWorkspaceIds =
    {
        "routes",
        "route-analysis",
        "scenario-analysis",
        "database",
        "tools",
        "ai-center",
        "help"
    };

    private static readonly string[] RibbonNavigationTargets =
    {
        "routes",
        "route-analysis",
        "scenario-analysis",
        "database",
        "tools",
        "ai-center",
        "help"
    };

    public NavigationWorkspaceAuditSnapshot BuildSnapshot(
        CommercialWorkspaceFrameworkService workspaceFramework,
        WorkspaceNavigationSnapshot navigation,
        WorkspaceActivationSnapshot activation,
        CrossWorkspaceContextSnapshot? crossWorkspaceContext)
    {
        var checks = new List<NavigationWorkspaceAuditCheck>();

        checks.AddRange(ValidateWorkspaceRegistry(workspaceFramework));
        checks.AddRange(ValidateNavigationSnapshot(navigation));
        checks.AddRange(ValidateActivationSnapshot(activation));
        checks.AddRange(ValidateCrossWorkspaceContext(crossWorkspaceContext));
        checks.AddRange(ValidateWorkspaceModuleContracts(workspaceFramework));
        checks.AddRange(ValidateRibbonNavigationTargets(workspaceFramework));

        var passed = checks.Count(x => x.Severity == NavigationWorkspaceAuditSeverity.Pass);
        var warnings = checks.Count(x => x.Severity == NavigationWorkspaceAuditSeverity.Warning);
        var blocking = checks.Count(x => x.Severity == NavigationWorkspaceAuditSeverity.Blocking);
        var score = CalculateScore(passed, warnings, blocking);
        var summary = blocking > 0
            ? $"RC30.2 Navigation & Workspace Audit: {blocking} блокирующих проблем, {warnings} предупреждений, готовность {score}%."
            : warnings > 0
                ? $"RC30.2 Navigation & Workspace Audit: навигация стабильна, есть {warnings} предупреждений, готовность {score}%."
                : $"RC30.2 Navigation & Workspace Audit: навигация и рабочие области прошли проверку, готовность {score}%.";

        return new NavigationWorkspaceAuditSnapshot(
            DateTime.UtcNow,
            workspaceFramework.GetWorkspaces().Count,
            navigation.Workspace?.Id ?? string.Empty,
            navigation.Position,
            navigation.Count,
            CalculateActivationScore(activation),
            score,
            passed,
            warnings,
            blocking,
            summary,
            checks.ToArray());
    }

    public string ExportMarkdown(NavigationWorkspaceAuditSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "ReleaseReadiness");

        Directory.CreateDirectory(folder);

        var filePath = Path.Combine(folder, "RC30_2_Navigation_Workspace_Audit.md");
        var lines = new List<string>
        {
            "# RC30.2 - Navigation & Workspace Audit",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Workspace count: {snapshot.WorkspaceCount}",
            $"Active workspace id: {(string.IsNullOrWhiteSpace(snapshot.ActiveWorkspaceId) ? "none" : snapshot.ActiveWorkspaceId)}",
            $"Navigation position: {snapshot.NavigationPosition}/{snapshot.NavigationCount}",
            $"Activation readiness score: {snapshot.ActivationReadinessScore}%",
            $"Navigation readiness score: {snapshot.ReadinessScore}%",
            $"Passed: {snapshot.PassedChecks}",
            $"Warnings: {snapshot.WarningChecks}",
            $"Blocking: {snapshot.BlockingChecks}",
            string.Empty,
            "## Summary",
            snapshot.Summary,
            string.Empty,
            "## Checks"
        };

        foreach (var check in snapshot.Checks)
        {
            lines.Add($"- [{check.Severity}] {check.Area}: {check.Message}");
        }

        File.WriteAllLines(filePath, lines);
        return filePath;
    }

    private static IEnumerable<NavigationWorkspaceAuditCheck> ValidateWorkspaceRegistry(CommercialWorkspaceFrameworkService workspaceFramework)
    {
        var workspaces = workspaceFramework.GetWorkspaces();
        var ids = workspaces.Select(x => x.Id).ToArray();
        var uniqueIds = ids.Distinct(StringComparer.OrdinalIgnoreCase).Count();

        yield return workspaces.Count >= RequiredWorkspaceIds.Length
            ? NavigationWorkspaceAuditCheck.Pass("Workspace registry", $"Registered workspaces: {workspaces.Count}.")
            : NavigationWorkspaceAuditCheck.Blocking("Workspace registry", $"Registered workspaces: {workspaces.Count}; expected at least {RequiredWorkspaceIds.Length}.");

        yield return uniqueIds == ids.Length
            ? NavigationWorkspaceAuditCheck.Pass("Workspace registry", "Workspace ids are unique.")
            : NavigationWorkspaceAuditCheck.Blocking("Workspace registry", "Duplicate workspace ids found.");

        foreach (var id in RequiredWorkspaceIds)
        {
            yield return workspaceFramework.GetWorkspace(id) is not null
                ? NavigationWorkspaceAuditCheck.Pass("Workspace registry", $"Required workspace registered: {id}.")
                : NavigationWorkspaceAuditCheck.Blocking("Workspace registry", $"Required workspace is missing: {id}.");
        }
    }

    private static IEnumerable<NavigationWorkspaceAuditCheck> ValidateNavigationSnapshot(WorkspaceNavigationSnapshot navigation)
    {
        if (navigation.Workspace is null)
        {
            yield return NavigationWorkspaceAuditCheck.Warning("Navigation state", "No active workspace snapshot yet. This is acceptable during initial startup before the first navigation.");
            yield break;
        }

        yield return NavigationWorkspaceAuditCheck.Pass("Navigation state", $"Active workspace: {navigation.Workspace.Title} ({navigation.Workspace.Id}).");

        yield return navigation.Position >= 1 && navigation.Position <= Math.Max(1, navigation.Count)
            ? NavigationWorkspaceAuditCheck.Pass("Navigation history", $"Navigation position is valid: {navigation.Position}/{navigation.Count}.")
            : NavigationWorkspaceAuditCheck.Warning("Navigation history", $"Navigation position may be inconsistent: {navigation.Position}/{navigation.Count}.");

        yield return navigation.RecentWorkspaces.Count <= 5
            ? NavigationWorkspaceAuditCheck.Pass("Navigation history", $"Recent workspace list is bounded: {navigation.RecentWorkspaces.Count}.")
            : NavigationWorkspaceAuditCheck.Warning("Navigation history", $"Recent workspace list should be bounded to 5, actual: {navigation.RecentWorkspaces.Count}.");
    }

    private static IEnumerable<NavigationWorkspaceAuditCheck> ValidateActivationSnapshot(WorkspaceActivationSnapshot activation)
    {
        var total = activation.ActiveWorkspaces + activation.WaitingWorkspaces;
        var activationScore = CalculateActivationScore(activation);

        yield return total > 0
            ? NavigationWorkspaceAuditCheck.Pass("Workspace activation", $"Activation checks available: {activation.ActiveWorkspaces}/{total}.")
            : NavigationWorkspaceAuditCheck.Warning("Workspace activation", "Activation snapshot has no checks yet.");

        yield return activationScore >= 0 && activationScore <= 100
            ? NavigationWorkspaceAuditCheck.Pass("Workspace activation", $"Activation readiness score is within range: {activationScore}%.")
            : NavigationWorkspaceAuditCheck.Blocking("Workspace activation", $"Activation readiness score is outside 0-100: {activationScore}%.");

        yield return !string.IsNullOrWhiteSpace(activation.Summary)
            ? NavigationWorkspaceAuditCheck.Pass("Workspace activation", "Activation summary is available.")
            : NavigationWorkspaceAuditCheck.Warning("Workspace activation", "Activation summary is empty.");

        yield return !string.IsNullOrWhiteSpace(activation.Details)
            ? NavigationWorkspaceAuditCheck.Pass("Workspace activation", "Activation details are available.")
            : NavigationWorkspaceAuditCheck.Warning("Workspace activation", "Activation details are empty.");
    }

    private static IEnumerable<NavigationWorkspaceAuditCheck> ValidateCrossWorkspaceContext(CrossWorkspaceContextSnapshot? context)
    {
        if (context is null)
        {
            yield return NavigationWorkspaceAuditCheck.Warning("Cross-workspace context", "Cross-workspace context is not available yet.");
            yield break;
        }

        yield return !string.IsNullOrWhiteSpace(context.ActiveWorkspaceId)
            ? NavigationWorkspaceAuditCheck.Pass("Cross-workspace context", $"Context workspace id: {context.ActiveWorkspaceId}.")
            : NavigationWorkspaceAuditCheck.Warning("Cross-workspace context", "Context workspace id is empty.");

        yield return !string.IsNullOrWhiteSpace(context.Status)
            ? NavigationWorkspaceAuditCheck.Pass("Cross-workspace context", "Context status is available.")
            : NavigationWorkspaceAuditCheck.Warning("Cross-workspace context", "Context status is empty.");

        yield return !string.IsNullOrWhiteSpace(context.LinkedWorkspaceText)
            ? NavigationWorkspaceAuditCheck.Pass("Cross-workspace context", "Linked workspace text is available.")
            : NavigationWorkspaceAuditCheck.Warning("Cross-workspace context", "Linked workspace text is empty.");
    }

    private static IEnumerable<NavigationWorkspaceAuditCheck> ValidateWorkspaceModuleContracts(CommercialWorkspaceFrameworkService workspaceFramework)
    {
        foreach (var workspace in workspaceFramework.GetWorkspaces())
        {
            yield return !string.IsNullOrWhiteSpace(workspace.Title)
                ? NavigationWorkspaceAuditCheck.Pass("Workspace contract", $"Workspace title exists: {workspace.Id}.")
                : NavigationWorkspaceAuditCheck.Blocking("Workspace contract", $"Workspace title is empty: {workspace.Id}.");

            yield return !string.IsNullOrWhiteSpace(workspace.NavigationPolicy)
                ? NavigationWorkspaceAuditCheck.Pass("Workspace contract", $"Navigation policy exists: {workspace.Id}.")
                : NavigationWorkspaceAuditCheck.Warning("Workspace contract", $"Navigation policy is empty: {workspace.Id}.");

            yield return workspace.Modules.Count > 0
                ? NavigationWorkspaceAuditCheck.Pass("Workspace modules", $"{workspace.Id}: modules registered: {workspace.Modules.Count}.")
                : NavigationWorkspaceAuditCheck.Warning("Workspace modules", $"{workspace.Id}: no module cards registered.");

            foreach (var module in workspace.Modules)
            {
                if (string.IsNullOrWhiteSpace(module.Title) || string.IsNullOrWhiteSpace(module.State))
                {
                    yield return NavigationWorkspaceAuditCheck.Warning("Workspace modules", $"{workspace.Id}: module has incomplete title/state.");
                }
            }
        }
    }

    private static IEnumerable<NavigationWorkspaceAuditCheck> ValidateRibbonNavigationTargets(CommercialWorkspaceFrameworkService workspaceFramework)
    {
        foreach (var target in RibbonNavigationTargets)
        {
            yield return workspaceFramework.GetWorkspace(target) is not null
                ? NavigationWorkspaceAuditCheck.Pass("Ribbon navigation target", $"Ribbon target resolves: {target}.")
                : NavigationWorkspaceAuditCheck.Blocking("Ribbon navigation target", $"Ribbon target does not resolve: {target}.");
        }
    }

    private static int CalculateActivationScore(WorkspaceActivationSnapshot activation)
    {
        var total = activation.ActiveWorkspaces + activation.WaitingWorkspaces;
        return total <= 0 ? 0 : Math.Clamp(activation.ActiveWorkspaces * 100 / total, 0, 100);
    }

    private static int CalculateScore(int passed, int warnings, int blocking)
    {
        var total = Math.Max(1, passed + warnings + blocking);
        var penalty = warnings * 7 + blocking * 25;
        return Math.Clamp(100 - penalty * 100 / (total * 10), 0, 100);
    }
}

public sealed record NavigationWorkspaceAuditSnapshot(
    DateTime CheckedAtUtc,
    int WorkspaceCount,
    string ActiveWorkspaceId,
    int NavigationPosition,
    int NavigationCount,
    int ActivationReadinessScore,
    int ReadinessScore,
    int PassedChecks,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    IReadOnlyList<NavigationWorkspaceAuditCheck> Checks)
{
    public static NavigationWorkspaceAuditSnapshot Empty { get; } = new(
        DateTime.MinValue,
        0,
        string.Empty,
        0,
        0,
        0,
        0,
        0,
        0,
        0,
        "Navigation & Workspace Audit еще не выполнен.",
        Array.Empty<NavigationWorkspaceAuditCheck>());
}

public sealed record NavigationWorkspaceAuditCheck(
    NavigationWorkspaceAuditSeverity Severity,
    string Area,
    string Message)
{
    public static NavigationWorkspaceAuditCheck Pass(string area, string message) => new(NavigationWorkspaceAuditSeverity.Pass, area, message);
    public static NavigationWorkspaceAuditCheck Warning(string area, string message) => new(NavigationWorkspaceAuditSeverity.Warning, area, message);
    public static NavigationWorkspaceAuditCheck Blocking(string area, string message) => new(NavigationWorkspaceAuditSeverity.Blocking, area, message);
}

public enum NavigationWorkspaceAuditSeverity
{
    Pass,
    Warning,
    Blocking
}
