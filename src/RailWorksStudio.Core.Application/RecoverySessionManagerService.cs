using System.Text.Json;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public sealed class RecoverySessionManagerService
{
    private readonly RecoveryIntegrityGuardService _integrityGuard = new();
    public RecoverySessionSnapshot CreateSession(IntelligentAssetRecoveryReport report, IEnumerable<RecoverySessionHistoryItem>? previousHistory = null)
    {
        var history = previousHistory?.ToList() ?? new List<RecoverySessionHistoryItem>();
        var snapshot = new RecoverySessionSnapshot
        {
            SessionId = Guid.NewGuid().ToString("N"),
            CreatedAtUtc = DateTime.UtcNow,
            RoutePath = report.RoutePath,
            AssetsPath = report.AssetsPath,
            RecoveryReport = report,
            SessionStatus = ChooseStatus(report),
            Summary = BuildSummary(report)
        };
        snapshot.Checkpoints = BuildCheckpoints(report);
        snapshot.IntegrityReport = _integrityGuard.Audit(report, snapshot);
        report.IntegrityReport = snapshot.IntegrityReport;
        history.Insert(0, new RecoverySessionHistoryItem
        {
            CreatedAtUtc = snapshot.CreatedAtUtc,
            SessionId = snapshot.SessionId,
            RoutePath = report.RoutePath,
            AssetsPath = report.AssetsPath,
            MissingCount = report.MissingCount,
            PackagePlanCount = report.PackagePlanCount,
            ReadyOperationCount = report.AutomaticRecoveryReadyCount,
            BlockedOperationCount = report.AutomaticRecoveryBlockedCount,
            ReleaseScore = report.ValidationReport.ReleaseScore,
            ReleaseStatus = report.ValidationReport.ReleaseStatus,
            Summary = snapshot.Summary
        });
        snapshot.History = history.Take(50).ToList();
        return snapshot;
    }

    public RecoverySessionSnapshot Load(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var result = JsonSerializer.Deserialize<RecoverySessionSnapshot>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (result == null)
        {
            throw new InvalidDataException("Recovery session file is empty or invalid.");
        }
        if (result.RecoveryReport == null) result.RecoveryReport = IntelligentAssetRecoveryReport.Empty;
        result.SessionStatus = string.IsNullOrWhiteSpace(result.SessionStatus) ? ChooseStatus(result.RecoveryReport) : result.SessionStatus;
        result.Summary = string.IsNullOrWhiteSpace(result.Summary) ? BuildSummary(result.RecoveryReport) : result.Summary;
        if (result.Checkpoints.Count == 0) result.Checkpoints = BuildCheckpoints(result.RecoveryReport);
        if (result.IntegrityReport == null || result.IntegrityReport.TotalChecks == 0) result.IntegrityReport = _integrityGuard.Audit(result.RecoveryReport, result);
        return result;
    }

    public void Save(string filePath, RecoverySessionSnapshot session)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string ChooseStatus(IntelligentAssetRecoveryReport report)
    {
        if (report.MissingCount == 0) return "Empty";
        if (report.ValidationReport.ReleaseStatus == "Ready" && report.AutomaticRecoveryBlockedCount == 0) return "Ready";
        if (report.ValidationReport.ReleaseStatus == "Blocked" || report.AutomaticRecoveryBlockedCount > 0) return "Blocked";
        return "Review";
    }

    private static string BuildSummary(IntelligentAssetRecoveryReport report)
    {
        if (report.MissingCount == 0) return "RC10.8 Recovery Audit & Integrity Guard: no missing assets in the current recovery session.";
        return $"RC10.8 Recovery Audit & Integrity Guard: session saved for {report.MissingCount:N0} missing assets, {report.PackagePlanCount:N0} package plans, {report.AutomaticRecoveryReadyCount:N0} ready dry-run operations, {report.AutomaticRecoveryBlockedCount:N0} blocked operations. Validation: {report.ValidationReport.ReleaseStatus}, score {report.ValidationReport.ReleaseScore:N0}%.";
    }

    private static List<RecoverySessionCheckpoint> BuildCheckpoints(IntelligentAssetRecoveryReport report)
    {
        var items = new List<RecoverySessionCheckpoint>();
        Add(items, "Recovery cards", report.RecoveryCards.Count > 0 ? "OK" : "Warning", $"{report.RecoveryCards.Count:N0} cards stored in session.");
        Add(items, "Candidate matcher", report.CandidateMatches.Count > 0 ? "OK" : "Warning", $"{report.CandidateMatches.Count:N0} ranked candidates stored.");
        Add(items, "Execution plan", report.ExecutionPlan.Count > 0 ? "OK" : "Warning", $"{report.ExecutionPlan.Count:N0} recovery execution steps stored.");
        Add(items, "Automatic dry-run", report.AutomaticRecovery.PlannedOperationCount > 0 ? "OK" : "Warning", $"{report.AutomaticRecovery.ReadyOperationCount:N0} ready, {report.AutomaticRecovery.BlockedOperationCount:N0} blocked.");
        Add(items, "Validation report", report.ValidationReport.TotalChecks > 0 ? report.ValidationReport.ReleaseStatus : "Warning", $"{report.ValidationReport.TotalChecks:N0} checks, score {report.ValidationReport.ReleaseScore:N0}%.");
        Add(items, "Rollback manager", report.RollbackReport.RollbackPointCount > 0 ? report.RollbackReport.Status : "Warning", $"{report.RollbackReport.RollbackPointCount:N0} rollback points, {report.RollbackReport.AvailableRollbackCount:N0} available, readiness {report.RollbackReport.RollbackReadinessScore:N0}%.");
        return items;
    }

    private static void Add(List<RecoverySessionCheckpoint> items, string name, string status, string details)
    {
        items.Add(new RecoverySessionCheckpoint { Order = items.Count + 1, Name = name, Status = status, Details = details });
    }
}
