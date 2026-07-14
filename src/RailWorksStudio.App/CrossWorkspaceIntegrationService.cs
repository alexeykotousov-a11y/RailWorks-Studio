using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC29.6 Cross Workspace Integration.
/// Provides a lightweight shared context contract between Route, Scenario,
/// Database, Tools and AI Center workspaces without forcing them into separate windows.
/// </summary>
public sealed class CrossWorkspaceIntegrationService
{
    private static readonly IReadOnlyDictionary<string, string[]> WorkspaceLinks = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["route-analysis"] = new[] { "scenario-analysis", "database", "tools", "ai-center" },
        ["scenario-analysis"] = new[] { "route-analysis", "database", "tools", "ai-center" },
        ["database"] = new[] { "route-analysis", "scenario-analysis", "tools", "ai-center" },
        ["tools"] = new[] { "route-analysis", "scenario-analysis", "database", "ai-center" },
        ["ai-center"] = new[] { "route-analysis", "scenario-analysis", "database", "tools" },
        ["routes"] = new[] { "route-analysis", "scenario-analysis", "database" },
        ["help"] = new[] { "routes", "route-analysis", "scenario-analysis", "database", "tools", "ai-center" }
    };

    public CrossWorkspaceContextSnapshot CreateSnapshot(string activeWorkspaceId, string routePath, string routeName, string scenarioName, string scenarioPath)
    {
        var normalizedWorkspaceId = string.IsNullOrWhiteSpace(activeWorkspaceId) ? "routes" : activeWorkspaceId.Trim();
        var normalizedRoutePath = routePath?.Trim() ?? string.Empty;
        var normalizedRouteName = string.IsNullOrWhiteSpace(routeName) ? ResolveRouteName(normalizedRoutePath) : routeName.Trim();
        var normalizedScenarioName = string.IsNullOrWhiteSpace(scenarioName) ? "Сценарий не выбран" : scenarioName.Trim();
        var normalizedScenarioPath = scenarioPath?.Trim() ?? string.Empty;
        var hasRoute = !string.IsNullOrWhiteSpace(normalizedRoutePath) && normalizedRoutePath != "—";
        var hasScenario = !string.IsNullOrWhiteSpace(normalizedScenarioPath) && normalizedScenarioPath != "—";
        var links = WorkspaceLinks.TryGetValue(normalizedWorkspaceId, out var linked)
            ? linked
            : Array.Empty<string>();

        var status = hasRoute
            ? $"Контекст активен: маршрут «{normalizedRouteName}» связан между рабочими областями."
            : "Контекст ожидает выбор маршрута: рабочие области готовы принять общий маршрут и сценарий.";

        var handoff = BuildHandoffText(normalizedWorkspaceId, hasRoute, hasScenario, normalizedRouteName, normalizedScenarioName);

        return new CrossWorkspaceContextSnapshot(
            normalizedWorkspaceId,
            normalizedRouteName,
            normalizedRoutePath,
            normalizedScenarioName,
            normalizedScenarioPath,
            hasRoute,
            hasScenario,
            links,
            status,
            handoff);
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

    private static string BuildHandoffText(string workspaceId, bool hasRoute, bool hasScenario, string routeName, string scenarioName)
    {
        var routePart = hasRoute ? $"Маршрут: {routeName}" : "Маршрут: не выбран";
        var scenarioPart = hasScenario ? $"Сценарий: {scenarioName}" : "Сценарий: не выбран";

        return workspaceId.ToLowerInvariant() switch
        {
            "route-analysis" => $"{routePart}. Из анализа маршрута можно перейти к сценариям, базе данных, инструментам или AI Center без потери выбранного маршрута.",
            "scenario-analysis" => $"{routePart}. {scenarioPart}. Сценарный контекст готов для проверки missing assets, rolling stock и AI-рекомендаций.",
            "database" => $"{routePart}. База данных получает тот же маршрутный контекст для фильтрации routes/assets/providers/rolling stock/scenarios.",
            "tools" => $"{routePart}. Инструменты получают общий контекст для Deep Scanner, Validation, Package Builder и Recovery.",
            "ai-center" => $"{routePart}. {scenarioPart}. AI Center получает общий контекст для рекомендаций, восстановления, обучения и confidence-оценок.",
            _ => $"{routePart}. {scenarioPart}. Cross-workspace контекст готов к передаче между разделами."
        };
    }
}

public sealed record CrossWorkspaceContextSnapshot(
    string ActiveWorkspaceId,
    string RouteName,
    string RoutePath,
    string ScenarioName,
    string ScenarioPath,
    bool HasRoute,
    bool HasScenario,
    IReadOnlyList<string> LinkedWorkspaceIds,
    string Status,
    string HandoffText)
{
    public string LinkedWorkspaceText => LinkedWorkspaceIds.Count == 0
        ? "Связанные области не заданы"
        : string.Join(" → ", LinkedWorkspaceIds.Select(FormatWorkspaceName));

    private static string FormatWorkspaceName(string id) => id.ToLowerInvariant() switch
    {
        "routes" => "Маршруты",
        "route-analysis" => "Анализ маршрута",
        "scenario-analysis" => "Анализ сценариев",
        "database" => "База данных",
        "tools" => "Инструменты",
        "ai-center" => "AI Центр",
        "help" => "Справка",
        _ => id
    };
}
