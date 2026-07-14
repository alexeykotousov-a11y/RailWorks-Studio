using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC30.5 Final Release Readiness Integration.
/// Combines every RC30 audit pass into one release gate that can be used by the
/// UI, diagnostics and final commercial release checklist. The service is read-only
/// and does not change navigation state, workspace state or scan data.
/// </summary>
public sealed class FinalReleaseReadinessIntegrationService
{
    public FinalReleaseReadinessSnapshot BuildSnapshot(
        CommercialReleaseReadinessSnapshot releaseReadiness,
        ArchitectureCodeAuditSnapshot architecture,
        RibbonUiAuditSnapshot ribbon,
        NavigationWorkspaceAuditSnapshot navigation,
        PerformanceMemoryAuditSnapshot performance,
        ReleaseReadinessDashboardSnapshot dashboard)
    {
        var gates = new List<FinalReleaseGateItem>
        {
            BuildGate("Build Health", "Base release validation", CalculateBuildScore(releaseReadiness), releaseReadiness.WarningChecks, releaseReadiness.BlockingChecks, releaseReadiness.Summary),
            BuildGate("Architecture", "RC30.0 Architecture & Code Audit", architecture.ReadinessScore, architecture.WarningChecks, architecture.BlockingChecks, architecture.Summary),
            BuildGate("UI / Ribbon", "RC30.1 UI & Ribbon Audit", ribbon.ReadinessScore, ribbon.WarningChecks, ribbon.BlockingChecks, ribbon.Summary),
            BuildGate("Navigation", "RC30.2 Navigation & Workspace Audit", navigation.ReadinessScore, navigation.WarningChecks, navigation.BlockingChecks, navigation.Summary),
            BuildGate("Performance / Memory", "RC30.3 Performance & Memory Audit", performance.ReadinessScore, performance.WarningChecks, performance.BlockingChecks, performance.Summary),
            BuildGate("Release Dashboard", "RC30.4 Release Readiness Dashboard", dashboard.OverallScore, dashboard.WarningChecks, dashboard.BlockingChecks, dashboard.Summary)
        };

        var blocking = gates.Sum(x => x.BlockingChecks);
        var warnings = gates.Sum(x => x.WarningChecks);
        var ready = gates.Count(x => x.Decision == FinalReleaseGateDecision.Ready);
        var review = gates.Count(x => x.Decision == FinalReleaseGateDecision.Warning);
        var blocked = gates.Count(x => x.Decision == FinalReleaseGateDecision.Blocked);
        var score = CalculateFinalScore(gates);
        var decision = blocking > 0
            ? FinalReleaseGateDecision.Blocked
            : warnings > 0 || score < 88
                ? FinalReleaseGateDecision.Warning
                : FinalReleaseGateDecision.Ready;

        var summary = decision switch
        {
            FinalReleaseGateDecision.Blocked => $"RC30.5 Final Release Gate: выпуск заблокирован — {blocking} блокирующих проверок, итоговый индекс {score}%.",
            FinalReleaseGateDecision.Warning => $"RC30.5 Final Release Gate: релизный контур интегрирован, требуется ревью — {warnings} предупреждений, итоговый индекс {score}%.",
            _ => $"RC30.5 Final Release Gate: все ключевые RC30 проверки интегрированы, итоговый индекс {score}%."
        };

        var nextAction = decision switch
        {
            FinalReleaseGateDecision.Blocked => "Устранить блокирующие проверки и повторить RC30.5 gate.",
            FinalReleaseGateDecision.Warning => "Проверить предупреждения и затем переходить к RC31 — Commercial Polish.",
            _ => "Можно переходить к RC31 — Commercial Polish и финальному UX-доведению."
        };

        return new FinalReleaseReadinessSnapshot(
            DateTime.UtcNow,
            score,
            decision,
            ready,
            review,
            blocked,
            warnings,
            blocking,
            summary,
            nextAction,
            BuildChecklist(gates, dashboard).ToArray(),
            gates.ToArray());
    }

    public string ExportMarkdown(FinalReleaseReadinessSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "ReleaseReadiness");

        Directory.CreateDirectory(folder);

        var filePath = Path.Combine(folder, "RC30_5_Final_Release_Readiness_Integration.md");
        var lines = new List<string>
        {
            "# RC30.5 - Final Release Readiness Integration",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Final score: {snapshot.FinalScore}%",
            $"Commercial release gate: {snapshot.Decision}",
            $"Ready gates: {snapshot.ReadyGates}",
            $"Warning gates: {snapshot.WarningGates}",
            $"Blocked gates: {snapshot.BlockedGates}",
            $"Warnings: {snapshot.WarningChecks}",
            $"Blocking: {snapshot.BlockingChecks}",
            string.Empty,
            "## Summary",
            snapshot.Summary,
            string.Empty,
            "## Next action",
            snapshot.NextAction,
            string.Empty,
            "## Final checklist"
        };

        foreach (var item in snapshot.Checklist)
        {
            lines.Add("- " + item);
        }

        lines.Add(string.Empty);
        lines.Add("## Gates");
        foreach (var gate in snapshot.Gates)
        {
            lines.Add($"- [{gate.Decision}] {gate.Name} — {gate.Score}%: {gate.Summary}");
        }

        File.WriteAllLines(filePath, lines);
        return filePath;
    }

    private static FinalReleaseGateItem BuildGate(
        string name,
        string source,
        int score,
        int warnings,
        int blocking,
        string summary)
    {
        var safeScore = Math.Clamp(score, 0, 100);
        var decision = blocking > 0
            ? FinalReleaseGateDecision.Blocked
            : warnings > 0 || safeScore < 85
                ? FinalReleaseGateDecision.Warning
                : FinalReleaseGateDecision.Ready;

        return new FinalReleaseGateItem(
            name,
            source,
            safeScore,
            decision,
            Math.Max(0, warnings),
            Math.Max(0, blocking),
            string.IsNullOrWhiteSpace(summary) ? "No summary available." : summary);
    }

    private static int CalculateBuildScore(CommercialReleaseReadinessSnapshot releaseReadiness)
    {
        var penalty = releaseReadiness.WarningChecks * 8 + releaseReadiness.BlockingChecks * 25;
        return Math.Clamp(100 - penalty, 0, 100);
    }

    private static int CalculateFinalScore(IReadOnlyList<FinalReleaseGateItem> gates)
    {
        if (gates.Count == 0)
        {
            return 0;
        }

        var average = gates.Average(x => x.Score);
        var warningPenalty = gates.Sum(x => x.WarningChecks) * 1.25d;
        var blockingPenalty = gates.Sum(x => x.BlockingChecks) * 15d;
        return Math.Clamp((int)Math.Round(average - warningPenalty - blockingPenalty, MidpointRounding.AwayFromZero), 0, 100);
    }

    private static IEnumerable<string> BuildChecklist(
        IReadOnlyList<FinalReleaseGateItem> gates,
        ReleaseReadinessDashboardSnapshot dashboard)
    {
        yield return gates.Any(x => x.Name == "Build Health" && x.Decision != FinalReleaseGateDecision.Blocked)
            ? "Build Health: базовый release validation подключен."
            : "Build Health: требуется проверка базового release validation.";

        yield return gates.Any(x => x.Name == "Architecture" && x.Decision != FinalReleaseGateDecision.Blocked)
            ? "Architecture: RC30.0 аудит включен в финальный gate."
            : "Architecture: есть блокирующие архитектурные замечания.";

        yield return gates.Any(x => x.Name == "UI / Ribbon" && x.Decision != FinalReleaseGateDecision.Blocked)
            ? "UI / Ribbon: RC30.1 аудит команд и Ribbon учтен."
            : "UI / Ribbon: требуется исправить блокирующие UI/Ribbon замечания.";

        yield return gates.Any(x => x.Name == "Navigation" && x.Decision != FinalReleaseGateDecision.Blocked)
            ? "Navigation: RC30.2 workspace-navigation проверка интегрирована."
            : "Navigation: требуется исправить блокирующие переходы workspace.";

        yield return gates.Any(x => x.Name == "Performance / Memory" && x.Decision != FinalReleaseGateDecision.Blocked)
            ? "Performance / Memory: RC30.3 runtime-аудит включен."
            : "Performance / Memory: есть блокирующие runtime/performance замечания.";

        yield return dashboard.Modules.Count > 0
            ? $"Dashboard: RC30.4 агрегирует {dashboard.Modules.Count} подсистем."
            : "Dashboard: подсистемы еще не агрегированы.";

        yield return dashboard.OverallScore >= 85
            ? "Overall Release Readiness: dashboard score достаточен для финального review."
            : "Overall Release Readiness: dashboard score ниже целевого порога 85%.";
    }
}

public sealed record FinalReleaseReadinessSnapshot(
    DateTime CheckedAtUtc,
    int FinalScore,
    FinalReleaseGateDecision Decision,
    int ReadyGates,
    int WarningGates,
    int BlockedGates,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    string NextAction,
    IReadOnlyList<string> Checklist,
    IReadOnlyList<FinalReleaseGateItem> Gates)
{
    public static FinalReleaseReadinessSnapshot Empty { get; } = new(
        DateTime.MinValue,
        0,
        FinalReleaseGateDecision.Warning,
        0,
        0,
        0,
        0,
        0,
        "RC30.5 Final Release Readiness Integration еще не выполнен.",
        "Запустите финальный release gate.",
        Array.Empty<string>(),
        Array.Empty<FinalReleaseGateItem>());
}

public sealed record FinalReleaseGateItem(
    string Name,
    string Source,
    int Score,
    FinalReleaseGateDecision Decision,
    int WarningChecks,
    int BlockingChecks,
    string Summary);

public enum FinalReleaseGateDecision
{
    Ready,
    Warning,
    Blocked
}
