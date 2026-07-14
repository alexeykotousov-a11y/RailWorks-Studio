using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryValidationReportService
{
    public RecoveryValidationReport Build(IntelligentAssetRecoveryReport report)
    {
        var validation = new RecoveryValidationReport
        {
            RoutePath = report.RoutePath,
            AssetsPath = report.AssetsPath
        };

        AddCheck(validation, report.MissingCount > 0 ? "Passed" : "Warning", "Input", "Route", "Missing asset dataset", report.MissingCount > 0 ? $"{report.MissingCount:N0} missing assets are available." : "No missing assets were detected.", "Run route scan before recovery validation if this is unexpected.");
        AddCheck(validation, report.PackagePlanCount > 0 ? "Passed" : "Warning", "Planning", "Packages", "Recovery package plan", report.PackagePlanCount > 0 ? $"{report.PackagePlanCount:N0} package plans created." : "No package plan was created.", "Build Recovery Platform before export.");
        AddCheck(validation, report.CandidateMatches.Count > 0 ? "Passed" : "Warning", "Matching", "Candidates", "Local candidate matcher", report.CandidateMatches.Count > 0 ? $"{report.CandidateMatches.Count:N0} candidate matches ranked." : "No local candidates found.", "Use manual package recognition for missing packages.");
        AddCheck(validation, report.ExecutionPlanCount > 0 ? "Passed" : "Warning", "Execution", "Plan", "Execution plan", report.ExecutionPlanCount > 0 ? $"{report.ExecutionPlanCount:N0} execution steps prepared." : "No execution steps prepared.", "Review recovery cards and package confidence.");
        AddCheck(validation, report.AutomaticRecovery.PlannedOperationCount > 0 ? "Passed" : "Warning", "Automatic Engine", "Dry Run", "Dry-run operation list", report.AutomaticRecovery.PlannedOperationCount > 0 ? $"{report.AutomaticRecovery.PlannedOperationCount:N0} dry-run operations prepared." : "No dry-run operations prepared.", "Run RC10.4 automatic engine before execution.");
        AddCheck(validation, report.BlockedByRiskCount == 0 ? "Passed" : "Failed", "Safety", "Risks", "Blocking recovery risks", report.BlockedByRiskCount == 0 ? "No blocking risk detected." : $"{report.BlockedByRiskCount:N0} blocking risks detected.", "Resolve high-risk packages before automatic recovery.", report.BlockedByRiskCount > 0);
        AddCheck(validation, report.AutomaticRecovery.BlockedOperationCount == 0 ? "Passed" : "Warning", "Safety", "Operations", "Blocked operations", report.AutomaticRecovery.BlockedOperationCount == 0 ? "No dry-run operation is blocked." : $"{report.AutomaticRecovery.BlockedOperationCount:N0} operations blocked by safety gates.", "Only execute operations marked Ready.");
        AddCheck(validation, report.OverallConfidence >= 70 ? "Passed" : report.OverallConfidence >= 45 ? "Warning" : "Failed", "Quality", "Confidence", "Overall confidence", $"Average confidence is {report.OverallConfidence:N0}%.", "Use exact packages or manual verification for low confidence recovery.", report.OverallConfidence < 45 && report.MissingCount > 0);

        var order = 1;
        validation.ReportItems.Add(new RecoveryReportExportItem { Order = order++, Section = "Summary", Title = "Recovery Status", Value = validation.ReleaseStatus, Status = "Info", Notes = validation.Summary });
        validation.ReportItems.Add(new RecoveryReportExportItem { Order = order++, Section = "Summary", Title = "Missing Assets", Value = report.MissingCount.ToString("N0"), Status = "Info", Notes = "Objects analyzed by Recovery Platform." });
        validation.ReportItems.Add(new RecoveryReportExportItem { Order = order++, Section = "Summary", Title = "Package Plans", Value = report.PackagePlanCount.ToString("N0"), Status = "Info", Notes = "Provider/product groups prepared for recovery." });
        validation.ReportItems.Add(new RecoveryReportExportItem { Order = order++, Section = "Safety", Title = "Ready Operations", Value = report.AutomaticRecovery.ReadyOperationCount.ToString("N0"), Status = "OK", Notes = "Operations passing dry-run safety gates." });
        validation.ReportItems.Add(new RecoveryReportExportItem { Order = order++, Section = "Safety", Title = "Blocked Operations", Value = report.AutomaticRecovery.BlockedOperationCount.ToString("N0"), Status = report.AutomaticRecovery.BlockedOperationCount == 0 ? "OK" : "Review", Notes = "Operations that must not be executed automatically." });
        validation.ReportItems.Add(new RecoveryReportExportItem { Order = order++, Section = "Quality", Title = "Release Score", Value = validation.ReleaseScore.ToString("N0") + "%", Status = validation.ReleaseStatus, Notes = "Computed from validation checks and confidence score." });

        Finalize(validation);
        return validation;
    }

    public void ExportJson(string filePath, RecoveryValidationReport report)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddCheck(RecoveryValidationReport report, string severity, string area, string packageName, string check, string result, string recommendation, bool blocksRelease = false)
    {
        report.Checks.Add(new RecoveryValidationCheckItem
        {
            Severity = severity,
            Area = area,
            PackageName = packageName,
            Check = check,
            Result = result,
            Recommendation = recommendation,
            BlocksRelease = blocksRelease
        });
    }

    private static void Finalize(RecoveryValidationReport report)
    {
        report.TotalChecks = report.Checks.Count;
        report.PassedChecks = report.Checks.Count(x => x.Severity.Equals("Passed", StringComparison.OrdinalIgnoreCase));
        report.WarningChecks = report.Checks.Count(x => x.Severity.Equals("Warning", StringComparison.OrdinalIgnoreCase));
        report.FailedChecks = report.Checks.Count(x => x.Severity.Equals("Failed", StringComparison.OrdinalIgnoreCase));
        var score = 100 - report.WarningChecks * 8 - report.FailedChecks * 20;
        if (report.Checks.Any(x => x.BlocksRelease)) score -= 15;
        report.ReleaseScore = Math.Clamp(score, 0, 100);
        report.ReleaseStatus = report.FailedChecks == 0 && !report.Checks.Any(x => x.BlocksRelease) && report.ReleaseScore >= 80 ? "Ready" : report.FailedChecks == 0 ? "Review" : "Blocked";
        report.Summary = $"RC10.5 Recovery Validation: {report.TotalChecks:N0} checks, {report.PassedChecks:N0} passed, {report.WarningChecks:N0} warnings, {report.FailedChecks:N0} failed. Release status: {report.ReleaseStatus}, score {report.ReleaseScore:N0}%.";
        foreach (var item in report.ReportItems.Where(x => x.Title == "Recovery Status"))
        {
            item.Value = report.ReleaseStatus;
            item.Status = report.ReleaseStatus;
            item.Notes = report.Summary;
        }
    }
}
