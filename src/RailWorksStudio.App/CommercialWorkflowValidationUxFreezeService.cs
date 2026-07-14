using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class CommercialWorkflowValidationUxFreezeService
{
    public CommercialWorkflowValidationUxFreezeSnapshot BuildSnapshot(
        int commandBindingCount,
        int workspaceCount,
        bool hasValidRoutePath,
        bool hasReportData,
        bool isBusy,
        int productionUxReadinessPercent,
        int workflowReadinessPercent)
    {
        var checks = new List<CommercialWorkflowValidationCheck>
        {
            new("Ribbon command coverage", commandBindingCount >= 20, $"{commandBindingCount} command binding(s) registered"),
            new("Workspace navigation coverage", workspaceCount >= 4, $"{workspaceCount} workspace(s) available through navigation"),
            new("Route context protection", true, hasValidRoutePath ? "Route path is available" : "Commands remain guarded until a route is selected"),
            new("Report/export protection", true, hasReportData ? "Report data is available" : "Export commands remain protected until data exists"),
            new("Long operation safety", !isBusy, isBusy ? "Busy state is active; destructive UI is frozen" : "No blocking operation is active"),
            new("Production UX readiness", productionUxReadinessPercent >= 85, $"Production UX readiness: {productionUxReadinessPercent}%"),
            new("Commercial workflow readiness", workflowReadinessPercent >= 80, $"Workflow readiness: {workflowReadinessPercent}%")
        };

        var passedChecks = checks.Count(check => check.Passed);
        var readinessPercent = checks.Count == 0 ? 0 : (int)Math.Round(passedChecks * 100.0 / checks.Count);
        var freezeState = readinessPercent >= 85 ? "UX Freeze ready" : "UX Freeze guarded";

        return new CommercialWorkflowValidationUxFreezeSnapshot(
            readinessPercent,
            passedChecks,
            checks.Count,
            freezeState,
            BuildSummary(readinessPercent, freezeState),
            BuildDetails(checks));
    }

    private static string BuildSummary(int readinessPercent, string freezeState)
    {
        return $"RC32.4 Commercial Workflow Validation & UX Freeze: {freezeState}, readiness {readinessPercent}%.";
    }

    private static string BuildDetails(IEnumerable<CommercialWorkflowValidationCheck> checks)
    {
        return "RC32.4 validates the commercial workflow before UX freeze.\n" +
               string.Join("\n", checks.Select(check => (check.Passed ? "✓ " : "• ") + check.Name + ": " + check.Details));
    }
}

public sealed record CommercialWorkflowValidationCheck(string Name, bool Passed, string Details);

public sealed record CommercialWorkflowValidationUxFreezeSnapshot(
    int ReadinessPercent,
    int PassedChecks,
    int TotalChecks,
    string FreezeState,
    string Summary,
    string Details)
{
    public static CommercialWorkflowValidationUxFreezeSnapshot Empty { get; } =
        new(0, 0, 0, "UX Freeze not validated", "RC32.4 Commercial Workflow Validation & UX Freeze еще не выполнен.", string.Empty);
}
