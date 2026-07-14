using System;

namespace RailWorksStudio.App;

public sealed class WorkspaceActivationBindingService
{
    public WorkspaceActivationSnapshot BuildSnapshot(WorkspaceActivationContext context)
    {
        var routeReady = context.HasRoutePath;
        var resultsReady = context.MissingAssetCount > 0 || context.FixCount > 0 || context.DependencyNodeCount > 1;
        var scenarioReady = context.ScenarioCount > 0;
        var recoveryReady = context.HasRecoveryData || context.AiRecommendationCount > 0;

        var active = CountTrue(routeReady, resultsReady, scenarioReady, recoveryReady);
        var waiting = 4 - active;
        var summary = waiting == 0
            ? "RC27.5: рабочие области активированы и привязаны к текущим данным."
            : $"RC27.5: активны {active} из 4 рабочих областей, ожидают данных {waiting}.";

        var details =
            Line("Маршрут", routeReady, routeReady ? "выбран и готов к анализу" : "ожидает выбора папки маршрута") + "\n" +
            Line("Результаты", resultsReady, resultsReady ? $"строк: {context.MissingAssetCount:N0}, исправлений: {context.FixCount:N0}" : "таблица скрывает пустое состояние и ждет сканирования") + "\n" +
            Line("Сценарии", scenarioReady, scenarioReady ? $"найдено: {context.ScenarioCount:N0}" : "ожидает выбранного маршрута со сценариями") + "\n" +
            Line("AI Recovery", recoveryReady, recoveryReady ? $"рекомендаций: {context.AiRecommendationCount:N0}" : "ожидает результатов сканирования или recovery-данных");

        return new WorkspaceActivationSnapshot(active, waiting, summary, details, routeReady, resultsReady, scenarioReady, recoveryReady);
    }

    private static int CountTrue(params bool[] values)
    {
        var count = 0;
        foreach (var value in values)
        {
            if (value) count++;
        }

        return count;
    }

    private static string Line(string name, bool ready, string detail) => (ready ? "✓ " : "• ") + name + " — " + detail;
}

public sealed record WorkspaceActivationContext(
    bool HasRoutePath,
    int MissingAssetCount,
    int FixCount,
    int DependencyNodeCount,
    int ScenarioCount,
    bool HasRecoveryData,
    int AiRecommendationCount);

public sealed record WorkspaceActivationSnapshot(
    int ActiveWorkspaces,
    int WaitingWorkspaces,
    string Summary,
    string Details,
    bool RouteReady,
    bool ResultsReady,
    bool ScenarioReady,
    bool RecoveryReady);
