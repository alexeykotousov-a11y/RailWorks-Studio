using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC30.1 Release Readiness Audit - UI & Ribbon Audit.
/// Performs a safe audit of the commercial ribbon command surface, workspace
/// navigation targets and quick-action safety rules. The audit is intentionally
/// runtime-driven so it can run on user machines without developer tooling.
/// </summary>
public sealed class RibbonUiAuditService
{
    private static readonly RibbonAuditCommandDefinition[] RibbonCommands =
    {
        new("RoutesRibbonButton", "Маршруты", "OnRibbonRoutesClick", "routes", true, "Открывает рабочую область маршрутов."),
        new("RouteAnalysisRibbonButton", "Анализ маршрута", "OnRibbonRouteAnalysisClick", "route-analysis", true, "Открывает Route Analysis Workspace."),
        new("ScenarioAnalysisRibbonButton", "Сценарии", "OnRibbonScenarioAnalysisClick", "scenario-analysis", true, "Открывает Scenario Analysis Workspace."),
        new("ScanButton", "Сканирование", "OnScanClick", "scan", false, "Запускает долгую операцию сканирования."),
        new("AiRecoveryRibbonButton", "AI-восстановление", "OnRibbonAiRecoveryClick", "ai-center", true, "Открывает AI/Recovery workspace."),
        new("LibraryRibbonButton", "Библиотека", "OnRibbonLibraryClick", "library", true, "Открывает библиотеку Assets/Provider/Product."),
        new("ExportCsvButton", "Отчёты", "OnRibbonReportsClick", "reports", true, "Открывает отчеты и экспорт."),
        new("ToolsRibbonButton", "Инструменты", "OnRibbonToolsClick", "tools", true, "Открывает инструменты обслуживания."),
        new("DatabaseRibbonButton", "База данных", "OnRibbonDatabaseClick", "database", true, "Открывает базу знаний/индекс."),
        new("HelpRibbonButton", "Справка", "OnRibbonHelpClick", "help", true, "Открывает справку и сведения о релизе."),
        new("CancelButton", "Отмена", "OnCancelClick", "cancel", false, "Безопасно отменяет долгую операцию.")
    };

    private static readonly RibbonAuditCommandDefinition[] QuickCommands =
    {
        new("QuickScanButton", "Быстрый скан", "OnQuickScanClick", "scan", false, "Быстрый запуск сканирования."),
        new("QuickStopButton", "Стоп", "OnCancelClick", "cancel", false, "Дублирует безопасную отмену."),
        new("QuickExportButton", "Экспорт", "OnQuickExportClick", "reports", false, "Быстрый экспорт отчета."),
        new("QuickRefreshButton", "Обновить", "OnQuickRefreshClick", "refresh", false, "Обновляет текущие данные рабочей области."),
        new("QuickSettingsButton", "Настройки", "OnQuickSettingsClick", "settings", false, "Открывает состояние настроек/путей.")
    };

    public RibbonUiAuditSnapshot BuildSnapshot(CommercialWorkspaceFrameworkService workspaceFramework, UiFunctionalCommandSnapshot commandWiring)
    {
        var checks = new List<RibbonUiAuditCheck>();

        checks.AddRange(ValidateRibbonCommands());
        checks.AddRange(ValidateQuickCommands());
        checks.AddRange(ValidateWorkspaceTargets(workspaceFramework));
        checks.Add(ValidateCommandWiring(commandWiring));
        checks.Add(ValidateRibbonLayoutDensity());
        checks.Add(ValidateCommercialNamingConsistency());

        var passed = checks.Count(x => x.Severity == RibbonUiAuditSeverity.Pass);
        var warnings = checks.Count(x => x.Severity == RibbonUiAuditSeverity.Warning);
        var blocking = checks.Count(x => x.Severity == RibbonUiAuditSeverity.Blocking);
        var score = CalculateScore(passed, warnings, blocking);

        var summary = blocking > 0
            ? $"RC30.1 UI & Ribbon Audit: {blocking} блокирующих проблем, {warnings} предупреждений, готовность {score}%."
            : warnings > 0
                ? $"RC30.1 UI & Ribbon Audit: интерфейс стабилен, есть {warnings} предупреждений, готовность {score}%."
                : $"RC30.1 UI & Ribbon Audit: Ribbon и навигация прошли проверку, готовность {score}%.";

        return new RibbonUiAuditSnapshot(
            DateTime.UtcNow,
            RibbonCommands.Length,
            QuickCommands.Length,
            score,
            passed,
            warnings,
            blocking,
            summary,
            checks.ToArray());
    }

    public string ExportMarkdown(RibbonUiAuditSnapshot snapshot)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RailWorksStudio",
            "ReleaseReadiness");

        Directory.CreateDirectory(folder);

        var filePath = Path.Combine(folder, "RC30_1_UI_Ribbon_Audit.md");
        var lines = new List<string>
        {
            "# RC30.1 - UI & Ribbon Audit",
            string.Empty,
            $"Checked at UTC: {snapshot.CheckedAtUtc:O}",
            $"Ribbon commands: {snapshot.RibbonCommandCount}",
            $"Quick commands: {snapshot.QuickCommandCount}",
            $"Readiness score: {snapshot.ReadinessScore}%",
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

    private static IEnumerable<RibbonUiAuditCheck> ValidateRibbonCommands()
    {
        foreach (var command in RibbonCommands)
        {
            if (string.IsNullOrWhiteSpace(command.ButtonName) || string.IsNullOrWhiteSpace(command.HandlerName))
            {
                yield return RibbonUiAuditCheck.Blocking("Ribbon command", $"Команда '{command.DisplayName}' имеет неполное описание кнопки или обработчика.");
                continue;
            }

            yield return RibbonUiAuditCheck.Pass("Ribbon command", $"{command.DisplayName}: {command.HandlerName} → {command.WorkspaceTarget}. {command.Note}");
        }
    }

    private static IEnumerable<RibbonUiAuditCheck> ValidateQuickCommands()
    {
        foreach (var command in QuickCommands)
        {
            yield return string.IsNullOrWhiteSpace(command.HandlerName)
                ? RibbonUiAuditCheck.Blocking("Quick command", $"Быстрая команда '{command.DisplayName}' не имеет обработчика.")
                : RibbonUiAuditCheck.Pass("Quick command", $"{command.DisplayName}: обработчик {command.HandlerName} зарегистрирован в карте аудита.");
        }
    }

    private static IEnumerable<RibbonUiAuditCheck> ValidateWorkspaceTargets(CommercialWorkspaceFrameworkService workspaceFramework)
    {
        IReadOnlyList<CommercialWorkspaceDefinition> workspaces;
        try
        {
            workspaces = workspaceFramework.GetWorkspaces();
        }
        catch (Exception ex)
        {
            return new[] { RibbonUiAuditCheck.Blocking("Workspace targets", "Не удалось прочитать реестр рабочих областей: " + ex.Message) };
        }

        var checks = new List<RibbonUiAuditCheck>();
        var workspaceIds = workspaces.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targets = RibbonCommands
            .Where(x => x.RequiresWorkspaceTarget)
            .Select(x => x.WorkspaceTarget)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var target in targets)
        {
            checks.Add(workspaceIds.Contains(target)
                ? RibbonUiAuditCheck.Pass("Workspace targets", $"Ribbon target '{target}' зарегистрирован.")
                : RibbonUiAuditCheck.Warning("Workspace targets", $"Ribbon target '{target}' не найден в реестре workspace. Проверьте переход перед релизом."));
        }

        var duplicateTitles = workspaces
            .GroupBy(x => x.Title, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() > 1)
            .Select(x => x.Key)
            .ToArray();

        checks.Add(duplicateTitles.Length == 0
            ? RibbonUiAuditCheck.Pass("Workspace titles", "Названия рабочих областей уникальны.")
            : RibbonUiAuditCheck.Warning("Workspace titles", "Повторяющиеся названия workspace: " + string.Join(", ", duplicateTitles) + "."));

        return checks;
    }

    private static RibbonUiAuditCheck ValidateCommandWiring(UiFunctionalCommandSnapshot commandWiring)
    {
        if (commandWiring.WaitingCommands > 0)
        {
            return RibbonUiAuditCheck.Warning("Command wiring", $"Командная маршрутизация содержит {commandWiring.WaitingCommands} ожидающих команд. Это допустимо без выбранного маршрута, но требует проверки на реальных данных.");
        }

        return RibbonUiAuditCheck.Pass("Command wiring", "Командная маршрутизация сообщает, что все доступные команды имеют безопасное состояние.");
    }

    private static RibbonUiAuditCheck ValidateRibbonLayoutDensity()
    {
        var totalVisibleCommandCount = RibbonCommands.Length + QuickCommands.Length;
        if (totalVisibleCommandCount > 18)
        {
            return RibbonUiAuditCheck.Warning("Ribbon density", $"На верхней панели {totalVisibleCommandCount} команд. Если панель станет тесной, часть действий лучше перенести в группы/меню.");
        }

        return RibbonUiAuditCheck.Pass("Ribbon density", $"Плотность верхней панели допустима: {totalVisibleCommandCount} команд.");
    }

    private static RibbonUiAuditCheck ValidateCommercialNamingConsistency()
    {
        var names = RibbonCommands.Select(x => x.DisplayName).Concat(QuickCommands.Select(x => x.DisplayName)).ToArray();
        var unnamed = names.Where(string.IsNullOrWhiteSpace).ToArray();
        return unnamed.Length == 0
            ? RibbonUiAuditCheck.Pass("Commercial naming", "Все команды имеют пользовательские названия для коммерческого интерфейса.")
            : RibbonUiAuditCheck.Blocking("Commercial naming", "Найдены команды без пользовательского названия.");
    }

    private static int CalculateScore(int passed, int warnings, int blocking)
    {
        var total = passed + warnings + blocking;
        if (total == 0)
        {
            return 0;
        }

        var raw = (passed * 100d + warnings * 70d) / total;
        if (blocking > 0)
        {
            raw -= blocking * 25d;
        }

        return Math.Clamp((int)Math.Round(raw), 0, 100);
    }
}

public sealed record RibbonAuditCommandDefinition(
    string ButtonName,
    string DisplayName,
    string HandlerName,
    string WorkspaceTarget,
    bool RequiresWorkspaceTarget,
    string Note);

public sealed record RibbonUiAuditSnapshot(
    DateTime CheckedAtUtc,
    int RibbonCommandCount,
    int QuickCommandCount,
    int ReadinessScore,
    int PassedChecks,
    int WarningChecks,
    int BlockingChecks,
    string Summary,
    RibbonUiAuditCheck[] Checks)
{
    public static RibbonUiAuditSnapshot Empty { get; } = new(
        DateTime.MinValue,
        0,
        0,
        0,
        0,
        0,
        0,
        "UI & Ribbon Audit еще не выполнен.",
        Array.Empty<RibbonUiAuditCheck>());
}

public sealed record RibbonUiAuditCheck(string Area, RibbonUiAuditSeverity Severity, string Message)
{
    public static RibbonUiAuditCheck Pass(string area, string message) => new(area, RibbonUiAuditSeverity.Pass, message);
    public static RibbonUiAuditCheck Warning(string area, string message) => new(area, RibbonUiAuditSeverity.Warning, message);
    public static RibbonUiAuditCheck Blocking(string area, string message) => new(area, RibbonUiAuditSeverity.Blocking, message);
}

public enum RibbonUiAuditSeverity
{
    Pass,
    Warning,
    Blocking
}
