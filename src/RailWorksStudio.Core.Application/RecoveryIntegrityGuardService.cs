using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryIntegrityGuardService
{
    public RecoveryIntegrityReport Audit(IntelligentAssetRecoveryReport report, RecoverySessionSnapshot? session = null)
    {
        var items = new List<RecoveryIntegrityAuditItem>();
        Add(items, report.MissingCount > 0 ? "Info" : "Warning", "Input", "Missing assets snapshot", $"Missing assets: {report.MissingCount:N0}.", report.MissingCount > 0 ? "Continue with recovery planning." : "Run a route scan before recovery.", report.MissingCount == 0);
        Add(items, report.RecoveryCards.Count == report.MissingCount ? "OK" : "Warning", "Recovery cards", "Card coverage", $"Cards: {report.RecoveryCards.Count:N0}; missing assets: {report.MissingCount:N0}.", "Every missing asset should have a recovery card.", report.RecoveryCards.Count == 0 && report.MissingCount > 0);
        Add(items, report.PackagePlans.Count > 0 ? "OK" : "Warning", "Package plans", "Package plan availability", $"Package plans: {report.PackagePlans.Count:N0}.", "Build package plans before automatic recovery.", report.PackagePlans.Count == 0 && report.MissingCount > 0);
        Add(items, report.CandidateMatches.Count >= report.PackagePlans.Count ? "OK" : "Warning", "Candidate matcher", "Candidate evidence", $"Candidates: {report.CandidateMatches.Count:N0}; package plans: {report.PackagePlans.Count:N0}.", "Review weak or missing candidates manually.", false);
        Add(items, report.ExecutionPlan.Count > 0 ? "OK" : "Warning", "Execution plan", "Executable steps", $"Execution steps: {report.ExecutionPlan.Count:N0}.", "Create a recovery action plan before execution.", report.ExecutionPlan.Count == 0 && report.MissingCount > 0);
        Add(items, report.Risks.Any(r => r.BlocksAutomaticRecovery) ? "Blocked" : "OK", "Risk gate", "Blocking risks", $"Blocking risks: {report.Risks.Count(r => r.BlocksAutomaticRecovery):N0}; total risks: {report.Risks.Count:N0}.", "Resolve blocking risks before enabling automatic recovery.", report.Risks.Any(r => r.BlocksAutomaticRecovery));
        Add(items, report.AutomaticRecovery.PlannedOperationCount > 0 ? "OK" : "Warning", "Automatic engine", "Dry-run operations", $"Planned: {report.AutomaticRecovery.PlannedOperationCount:N0}; ready: {report.AutomaticRecovery.ReadyOperationCount:N0}; blocked: {report.AutomaticRecovery.BlockedOperationCount:N0}.", "Run dry-run and review blocked operations.", report.AutomaticRecovery.PlannedOperationCount == 0 && report.MissingCount > 0);
        Add(items, report.AutomaticRecovery.WriteOperationCount == 0 ? "OK" : "Blocked", "Safety", "Write operation guard", $"Write operations recorded: {report.AutomaticRecovery.WriteOperationCount:N0}.", "RC10 recovery planning must stay in safe dry-run mode until explicit execution is implemented.", report.AutomaticRecovery.WriteOperationCount > 0);
        Add(items, report.ValidationReport.ReleaseStatus == "Ready" ? "OK" : report.ValidationReport.ReleaseStatus == "Blocked" ? "Blocked" : "Warning", "Validation", "Release validation", $"Status: {report.ValidationReport.ReleaseStatus}; score: {report.ValidationReport.ReleaseScore:N0}%; failed: {report.ValidationReport.FailedChecks:N0}.", "Fix failed validation checks before recovery execution.", report.ValidationReport.ReleaseStatus == "Blocked" || report.ValidationReport.FailedChecks > 0);
        if (session != null && session != RecoverySessionSnapshot.Empty)
        {
            Add(items, string.IsNullOrWhiteSpace(session.SessionId) ? "Blocked" : "OK", "Session", "Session identity", string.IsNullOrWhiteSpace(session.SessionId) ? "SessionId is empty." : $"SessionId: {session.SessionId}", "Save a valid recovery session snapshot.", string.IsNullOrWhiteSpace(session.SessionId));
            Add(items, session.Checkpoints.Count > 0 ? "OK" : "Warning", "Session", "Checkpoint integrity", $"Checkpoints: {session.Checkpoints.Count:N0}; history: {session.History.Count:N0}.", "Session should contain checkpoints and history for auditability.", session.Checkpoints.Count == 0);
            Add(items, session.RoutePath == report.RoutePath && session.AssetsPath == report.AssetsPath ? "OK" : "Warning", "Session", "Path consistency", $"Session route/assets match current report: {session.RoutePath == report.RoutePath && session.AssetsPath == report.AssetsPath}.", "Reload or rebuild the session if route/assets paths differ.", false);
        }
        var blocked = items.Count(x => x.BlocksAutomaticRecovery);
        var warnings = items.Count(x => x.Severity == "Warning");
        var passed = items.Count(x => x.Severity == "OK" || x.Severity == "Info");
        var score = Math.Max(0, Math.Min(100, 100 - blocked * 18 - warnings * 6));
        var status = blocked > 0 ? "Blocked" : warnings > 0 ? "Review" : "Ready";
        return new RecoveryIntegrityReport
        {
            Status = status,
            TotalChecks = items.Count,
            PassedChecks = passed,
            WarningChecks = warnings,
            BlockedChecks = blocked,
            IntegrityScore = score,
            Items = items,
            Summary = $"RC10.8 Integrity Guard: {status}. Score {score:N0}%. Checks {items.Count:N0}, warnings {warnings:N0}, blocked {blocked:N0}."
        };
    }

    public void ExportJson(string filePath, RecoveryIntegrityReport report)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void Add(List<RecoveryIntegrityAuditItem> items, string severity, string area, string finding, string evidence, string recommendation, bool blocks)
    {
        items.Add(new RecoveryIntegrityAuditItem
        {
            Order = items.Count + 1,
            Severity = severity,
            Area = area,
            Finding = finding,
            Evidence = evidence,
            Recommendation = recommendation,
            BlocksAutomaticRecovery = blocks
        });
    }
}
