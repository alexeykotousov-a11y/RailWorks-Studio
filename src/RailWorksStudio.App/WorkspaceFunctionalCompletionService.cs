using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class WorkspaceFunctionalCompletionService
{
    public WorkspaceFunctionalCompletionSnapshot BuildSnapshot(
        string workspaceId,
        string workspaceTitle,
        bool hasRoute,
        bool hasReportData,
        bool isBusy)
    {
        var actions = BuildActions(workspaceId, hasRoute, hasReportData, isBusy).ToArray();
        var enabledCount = actions.Count(a => a.IsEnabled);
        var summary = $"RC31.5: {workspaceTitle} — доступно действий {enabledCount}/{actions.Length}.";
        var details =
            "Workspace Functional Completion / Workflow Integration: Refresh / Analyze / Export / Validate подключены к общей логике, " +
            "а недоступные действия получают явное disabled-состояние вместо пустого клика.";

        return new WorkspaceFunctionalCompletionSnapshot(
            workspaceId,
            workspaceTitle,
            actions.Length,
            enabledCount,
            summary,
            details,
            actions);
    }

    private static IEnumerable<WorkspaceFunctionalAction> BuildActions(string workspaceId, bool hasRoute, bool hasReportData, bool isBusy)
    {
        var canInteract = !isBusy;
        var canAnalyze = canInteract && hasRoute;
        var canExport = canInteract && (hasReportData || hasRoute);

        yield return new WorkspaceFunctionalAction(
            "refresh",
            "Обновить",
            canInteract,
            "Обновляет текущую рабочую область и перечитывает выбранные папки.");

        yield return new WorkspaceFunctionalAction(
            "analyze",
            "Анализ",
            canAnalyze,
            hasRoute
                ? "Запускает существующий конвейер анализа выбранного маршрута."
                : "Недоступно, пока не выбрана папка маршрута.");

        yield return new WorkspaceFunctionalAction(
            "export",
            "Экспорт",
            canExport,
            hasReportData
                ? "Экспортирует подготовленные результаты."
                : "Откроет область отчетов и покажет, какие данные нужно подготовить.");

        yield return new WorkspaceFunctionalAction(
            "validate",
            "Проверить",
            canInteract,
            "Проверяет готовность текущей рабочей области и безопасные состояния команд.");

        foreach (var navigationAction in BuildNavigationActions(workspaceId, canInteract))
        {
            yield return navigationAction;
        }
    }

    private static IEnumerable<WorkspaceFunctionalAction> BuildNavigationActions(string workspaceId, bool canInteract)
    {
        if (!workspaceId.Equals("route-analysis", StringComparison.OrdinalIgnoreCase))
        {
            yield return new WorkspaceFunctionalAction("route-analysis", "Маршрут", canInteract, "Открыть рабочую область анализа маршрута.");
        }

        if (!workspaceId.Equals("scenario-analysis", StringComparison.OrdinalIgnoreCase))
        {
            yield return new WorkspaceFunctionalAction("scenario-analysis", "Сценарии", canInteract, "Открыть рабочую область анализа сценариев.");
        }

        if (!workspaceId.Equals("ai-center", StringComparison.OrdinalIgnoreCase))
        {
            yield return new WorkspaceFunctionalAction("ai-center", "AI Center", canInteract, "Открыть AI Center.");
        }

        if (!workspaceId.Equals("database", StringComparison.OrdinalIgnoreCase))
        {
            yield return new WorkspaceFunctionalAction("database", "База", canInteract, "Открыть рабочую область базы данных.");
        }

        if (!workspaceId.Equals("reports", StringComparison.OrdinalIgnoreCase))
        {
            yield return new WorkspaceFunctionalAction("reports", "Отчёты", canInteract, "Открыть рабочую область отчетов.");
        }

        yield return new WorkspaceFunctionalAction("settings", "Настройки", canInteract, "Открыть настройки приложения.");
        yield return new WorkspaceFunctionalAction("help", "Справка", true, "Открыть справочную рабочую область.");
    }
}

public sealed record WorkspaceFunctionalCompletionSnapshot(
    string WorkspaceId,
    string WorkspaceTitle,
    int TotalActions,
    int EnabledActions,
    string Summary,
    string Details,
    IReadOnlyList<WorkspaceFunctionalAction> Actions)
{
    public static WorkspaceFunctionalCompletionSnapshot Empty { get; } =
        new(
            string.Empty,
            string.Empty,
            0,
            0,
            "RC31.5: Workspace Functional Completion / Workflow Integration ожидает активацию рабочей области.",
            string.Empty,
            Array.Empty<WorkspaceFunctionalAction>());
}

public sealed record WorkspaceFunctionalAction(
    string Id,
    string Title,
    bool IsEnabled,
    string Hint);
