using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC31.5 Commercial Workflow Integration.
/// Connects the commercial user journey between route selection, analysis,
/// AI/database/tools and reports without replacing the already stable workspaces.
/// </summary>
public sealed class CommercialWorkflowIntegrationService
{
    private static readonly IReadOnlyList<CommercialWorkflowStep> Steps = new[]
    {
        new CommercialWorkflowStep("routes", "1", "Выбор маршрута", "Выберите папку маршрута или Content\\Routes."),
        new CommercialWorkflowStep("route-analysis", "2", "Анализ маршрута", "Проверьте структуру, здоровье и missing assets выбранного маршрута."),
        new CommercialWorkflowStep("scenario-analysis", "3", "Сценарии", "Оцените сценарии, трафик, consist-файлы и сценарные зависимости."),
        new CommercialWorkflowStep("ai-center", "4", "AI Center", "Получите рекомендации, восстановление, learning и confidence-оценки."),
        new CommercialWorkflowStep("database", "5", "База данных", "Проверьте providers/products, assets, rolling stock и индекс."),
        new CommercialWorkflowStep("tools", "6", "Инструменты", "Запустите validation, optimizer, package builder и recovery workflow."),
        new CommercialWorkflowStep("reports", "7", "Отчёты", "Экспортируйте результат анализа, план восстановления и клиентские отчёты.")
    };

    public CommercialWorkflowSnapshot CreateSnapshot(
        string activeWorkspaceId,
        string routePath,
        string routeName,
        string scenarioName,
        bool hasReportData,
        bool isBusy)
    {
        var workspaceId = string.IsNullOrWhiteSpace(activeWorkspaceId) ? "routes" : activeWorkspaceId.Trim();
        var routeSelected = !string.IsNullOrWhiteSpace(routePath) && routePath.Trim() != "—";
        var displayRoute = string.IsNullOrWhiteSpace(routeName) || routeName == "—" ? ResolveRouteName(routePath) : routeName.Trim();
        var displayScenario = string.IsNullOrWhiteSpace(scenarioName) || scenarioName == "—" ? "Сценарий не выбран" : scenarioName.Trim();
        var currentStepIndex = Math.Max(0, Steps.ToList().FindIndex(s => s.WorkspaceId.Equals(workspaceId, StringComparison.OrdinalIgnoreCase)));
        var currentStep = Steps[currentStepIndex];
        var nextStep = ResolveNextStep(currentStepIndex, routeSelected, hasReportData);
        var completed = ResolveCompletedStepCount(currentStepIndex, routeSelected, hasReportData);
        var readiness = (int)Math.Round(completed / (double)Steps.Count * 100d);
        var status = BuildStatus(routeSelected, hasReportData, isBusy, displayRoute, currentStep.Title);
        var handoff = BuildHandoff(currentStep, nextStep, routeSelected, hasReportData, displayRoute, displayScenario);
        var steps = BuildStepStates(currentStepIndex, routeSelected, hasReportData).ToArray();

        return new CommercialWorkflowSnapshot(
            workspaceId,
            currentStep.Title,
            nextStep?.WorkspaceId ?? string.Empty,
            nextStep?.Title ?? "Workflow complete",
            displayRoute,
            displayScenario,
            routeSelected,
            hasReportData,
            isBusy,
            readiness,
            status,
            handoff,
            steps);
    }

    private static IEnumerable<CommercialWorkflowStepState> BuildStepStates(int currentStepIndex, bool routeSelected, bool hasReportData)
    {
        for (var i = 0; i < Steps.Count; i++)
        {
            var step = Steps[i];
            var isCurrent = i == currentStepIndex;
            var isComplete = i < currentStepIndex ||
                             (step.WorkspaceId.Equals("routes", StringComparison.OrdinalIgnoreCase) && routeSelected) ||
                             (step.WorkspaceId.Equals("reports", StringComparison.OrdinalIgnoreCase) && hasReportData);
            var isBlocked = RequiresRoute(step.WorkspaceId) && !routeSelected;
            var state = isCurrent ? "Активно" : isBlocked ? "Ожидает маршрут" : isComplete ? "Выполнено" : "Готово";
            yield return new CommercialWorkflowStepState(step.WorkspaceId, step.Number, step.Title, step.Description, state, isCurrent, isComplete, !isBlocked);
        }
    }

    private static int ResolveCompletedStepCount(int currentStepIndex, bool routeSelected, bool hasReportData)
    {
        var baseCount = routeSelected ? Math.Max(1, currentStepIndex + 1) : 0;
        if (hasReportData)
        {
            baseCount = Math.Max(baseCount, Steps.Count);
        }

        return Math.Clamp(baseCount, 0, Steps.Count);
    }

    private static CommercialWorkflowStep? ResolveNextStep(int currentStepIndex, bool routeSelected, bool hasReportData)
    {
        if (!routeSelected)
        {
            return Steps.First(s => s.WorkspaceId.Equals("routes", StringComparison.OrdinalIgnoreCase));
        }

        if (!hasReportData && currentStepIndex < Steps.Count - 1)
        {
            return Steps[currentStepIndex + 1];
        }

        return hasReportData ? Steps.Last() : null;
    }

    private static bool RequiresRoute(string workspaceId) => workspaceId is "route-analysis" or "scenario-analysis" or "ai-center" or "database" or "tools" or "reports";

    private static string BuildStatus(bool routeSelected, bool hasReportData, bool isBusy, string routeName, string currentStepTitle)
    {
        if (isBusy)
        {
            return "Workflow занят: выполняется операция, связанные команды получают безопасное состояние.";
        }

        if (!routeSelected)
        {
            return "Workflow ожидает выбор маршрута. После выбора маршрута данные будут передаваться между Analysis, AI, Database, Tools и Reports.";
        }

        return hasReportData
            ? $"Workflow готов к коммерческому завершению: маршрут «{routeName}» проанализирован, отчеты доступны. Текущий шаг: {currentStepTitle}."
            : $"Workflow активен: маршрут «{routeName}» выбран, следующий шаг — анализ и подготовка данных. Текущий шаг: {currentStepTitle}.";
    }

    private static string BuildHandoff(CommercialWorkflowStep currentStep, CommercialWorkflowStep? nextStep, bool routeSelected, bool hasReportData, string routeName, string scenarioName)
    {
        var routePart = routeSelected ? $"Маршрут: {routeName}" : "Маршрут: не выбран";
        var reportPart = hasReportData ? "Отчеты: готовы" : "Отчеты: ожидают анализ";
        var nextPart = nextStep == null ? "Следующий шаг: workflow завершен" : $"Следующий шаг: {nextStep.Title}";
        return $"{routePart}. Сценарий: {scenarioName}. {reportPart}. Текущий шаг: {currentStep.Number}. {currentStep.Title}. {nextPart}.";
    }

    private static string ResolveRouteName(string routePath)
    {
        if (string.IsNullOrWhiteSpace(routePath))
        {
            return "Маршрут не выбран";
        }

        try
        {
            var name = System.IO.Path.GetFileName(routePath.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
            return string.IsNullOrWhiteSpace(name) ? routePath : name;
        }
        catch
        {
            return routePath;
        }
    }
}

public sealed record CommercialWorkflowStep(string WorkspaceId, string Number, string Title, string Description);

public sealed record CommercialWorkflowStepState(
    string WorkspaceId,
    string Number,
    string Title,
    string Description,
    string State,
    bool IsCurrent,
    bool IsComplete,
    bool IsAvailable);

public sealed record CommercialWorkflowSnapshot(
    string ActiveWorkspaceId,
    string CurrentStepTitle,
    string NextWorkspaceId,
    string NextStepTitle,
    string RouteName,
    string ScenarioName,
    bool HasRoute,
    bool HasReportData,
    bool IsBusy,
    int ReadinessPercent,
    string Status,
    string HandoffText,
    IReadOnlyList<CommercialWorkflowStepState> Steps)
{
    public static CommercialWorkflowSnapshot Empty { get; } = new(
        "routes",
        "Выбор маршрута",
        "routes",
        "Выбор маршрута",
        "Маршрут не выбран",
        "Сценарий не выбран",
        false,
        false,
        false,
        0,
        "RC31.5 workflow ожидает первый маршрут.",
        "Выберите маршрут, чтобы связать рабочие области в единый коммерческий сценарий.",
        Array.Empty<CommercialWorkflowStepState>());
}
