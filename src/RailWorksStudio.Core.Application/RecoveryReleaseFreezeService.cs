using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoveryReleaseFreezeService
{
    public RecoveryReleaseFreezeReport BuildFreezeReport(IntelligentAssetRecoveryReport report, RecoverySessionSnapshot? session = null)
    {
        var result = new RecoveryReleaseFreezeReport();
        if (report == null || (report.MissingCount == 0 && report.PackagePlanCount == 0 && report.ExecutionPlanCount == 0))
        {
            result.Status = "Review";
            result.Summary = "RC10.9 Release Freeze: no recovery data is available. Build RC10 analysis before freezing the release candidate.";
            AddChecklist(result, "Recovery data", "Review", true, "Recovery report is empty or was not built in this session.");
            Finish(result);
            return result;
        }

        AddModule(result, 1, "RC10.0 Intelligent Asset Recovery Platform", report.RecoveryCards.Count > 0, report.OverallConfidence, $"Cards {report.RecoveryCards.Count:N0}; confidence {report.OverallConfidence:N0}%", "Keep confidence above 60% before commercial release.");
        AddModule(result, 2, "RC10.1 Recovery Candidate Matcher", report.CandidateMatches.Count > 0, AverageMatchScore(report), $"Candidate matches {report.CandidateMatches.Count:N0}.", "Review low-score candidates before one-click recovery.");
        AddModule(result, 3, "RC10.2 Recovery Action Planner", report.ExecutionPlan.Count > 0, PlanScore(report), $"Plan items {report.ExecutionPlan.Count:N0}; ready {report.ReadyToRecoverCount:N0}; blocked {report.BlockedByRiskCount:N0}.", "Blocked actions must remain manual-only.");
        AddModule(result, 4, "RC10.4 Automatic Recovery Engine", report.AutomaticRecoveryOperationCount > 0, AutomaticScore(report), $"Operations {report.AutomaticRecoveryOperationCount:N0}; ready {report.AutomaticRecoveryReadyCount:N0}; blocked {report.AutomaticRecoveryBlockedCount:N0}.", "Write operations must stay guarded by dry-run and backup checks.");
        AddModule(result, 5, "RC10.5 Validation Report Center", report.ValidationReport.TotalChecks > 0, report.ValidationReport.ReleaseScore, $"Checks {report.ValidationReport.TotalChecks:N0}; warnings {report.ValidationReport.WarningChecks:N0}; failed {report.ValidationReport.FailedChecks:N0}.", "Resolve failed validation checks before release.");
        AddModule(result, 6, "RC10.6 Recovery Session Manager", session != null && session.Checkpoints.Count > 0, SessionScore(session), $"Checkpoints {session?.Checkpoints.Count ?? 0:N0}; history {session?.History.Count ?? 0:N0}.", "Save a session snapshot before handing the build to testers.");
        AddModule(result, 7, "RC10.7 Integrity Guard", report.IntegrityReport.TotalChecks > 0, report.IntegrityReport.IntegrityScore, $"Integrity checks {report.IntegrityReport.TotalChecks:N0}; blocked {report.IntegrityReport.BlockedChecks:N0}.", "Any blocking integrity finding must prevent automatic recovery.");
        AddModule(result, 8, "RC10.8 Rollback Manager", report.RollbackReport.RollbackPointCount > 0, report.RollbackReport.RollbackReadinessScore, $"Rollback points {report.RollbackReport.RollbackPointCount:N0}; available {report.RollbackReport.AvailableRollbackCount:N0}; blocked {report.RollbackReport.BlockedRollbackCount:N0}.", "Rollback plan must be refreshed after every recovery execution.");

        AddChecklist(result, "Missing asset coverage", report.MissingCount > 0 ? "Ready" : "Review", report.MissingCount == 0, $"Missing assets detected: {report.MissingCount:N0}.");
        AddChecklist(result, "Risk gating", report.BlockedByRiskCount == 0 ? "Ready" : "Review", false, $"Risk-blocked plan items: {report.BlockedByRiskCount:N0}. They stay excluded from automatic execution.");
        AddChecklist(result, "Validation gate", report.ValidationReport.FailedChecks == 0 ? "Ready" : "Blocked", report.ValidationReport.FailedChecks > 0, $"Validation failed checks: {report.ValidationReport.FailedChecks:N0}.");
        AddChecklist(result, "Integrity gate", report.IntegrityReport.BlockedChecks == 0 ? "Ready" : "Blocked", report.IntegrityReport.BlockedChecks > 0, $"Integrity blocked checks: {report.IntegrityReport.BlockedChecks:N0}.");
        AddChecklist(result, "Rollback gate", report.RollbackReport.BlockedRollbackCount == 0 ? "Ready" : "Review", false, $"Rollback blocked points: {report.RollbackReport.BlockedRollbackCount:N0}.");
        AddChecklist(result, "Session persistence", session != null && session.Checkpoints.Count > 0 ? "Ready" : "Review", false, $"Session status: {session?.SessionStatus ?? "Not built"}.");

        Finish(result);
        return result;
    }

    public void ExportJson(string filePath, RecoveryReleaseFreezeReport report)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void AddModule(RecoveryReleaseFreezeReport result, int order, string module, bool hasData, int score, string evidence, string recommendation)
    {
        score = Math.Max(0, Math.Min(100, score));
        var status = !hasData ? "Review" : score >= 75 ? "Ready" : score >= 45 ? "Review" : "Blocked";
        result.Modules.Add(new RecoveryReleaseFreezeModuleStatus { Order = order, Module = module, Status = status, Score = score, Evidence = evidence, Recommendation = recommendation });
    }

    private static void AddChecklist(RecoveryReleaseFreezeReport result, string area, string status, bool blocksRelease, string details)
    {
        result.Checklist.Add(new RecoveryReleaseFreezeChecklistItem { Order = result.Checklist.Count + 1, Area = area, Result = status, BlocksRelease = blocksRelease, Details = details });
    }

    private static void Finish(RecoveryReleaseFreezeReport result)
    {
        result.ModuleCount = result.Modules.Count;
        result.ReadyModuleCount = result.Modules.Count(x => x.Status == "Ready");
        result.ReviewModuleCount = result.Modules.Count(x => x.Status == "Review");
        result.BlockedModuleCount = result.Modules.Count(x => x.Status == "Blocked");
        result.ChecklistCount = result.Checklist.Count;
        result.BlockingIssueCount = result.Checklist.Count(x => x.BlocksRelease) + result.BlockedModuleCount;
        result.FreezeScore = result.ModuleCount == 0 ? 0 : (int)Math.Round(result.Modules.Sum(x => x.Score) / (double)result.ModuleCount);
        result.Status = result.BlockingIssueCount > 0 ? "Blocked" : result.ReviewModuleCount > 0 ? "Release Review" : "Release Ready";
        result.Summary = $"RC10.9 Release Freeze: {result.Status}. Modules ready {result.ReadyModuleCount:N0}/{result.ModuleCount:N0}, review {result.ReviewModuleCount:N0}, blocked {result.BlockedModuleCount:N0}. Freeze score {result.FreezeScore:N0}%.";
    }

    private static int AverageMatchScore(IntelligentAssetRecoveryReport report)
    {
        return report.CandidateMatches.Count == 0 ? 0 : (int)Math.Round(report.CandidateMatches.Average(x => x.MatchScore));
    }

    private static int PlanScore(IntelligentAssetRecoveryReport report)
    {
        return report.ExecutionPlanCount == 0 ? 0 : (int)Math.Round((report.ReadyToRecoverCount * 100.0 + Math.Max(0, report.ExecutionPlanCount - report.ReadyToRecoverCount - report.BlockedByRiskCount) * 55.0) / report.ExecutionPlanCount);
    }

    private static int AutomaticScore(IntelligentAssetRecoveryReport report)
    {
        return report.AutomaticRecoveryOperationCount == 0 ? 0 : (int)Math.Round((report.AutomaticRecoveryReadyCount * 100.0 + Math.Max(0, report.AutomaticRecoveryOperationCount - report.AutomaticRecoveryReadyCount - report.AutomaticRecoveryBlockedCount) * 50.0) / report.AutomaticRecoveryOperationCount);
    }

    private static int SessionScore(RecoverySessionSnapshot? session)
    {
        if (session == null || session.Checkpoints.Count == 0) return 0;
        var ready = session.Checkpoints.Count(x => x.Status == "Ready" || x.Status == "Saved" || x.Status == "Complete");
        return (int)Math.Round(ready * 100.0 / session.Checkpoints.Count);
    }
}
