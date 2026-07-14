using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>RC38.2: read-only impact simulation performed before any recovery transaction.</summary>
public sealed class AiRecoverySimulationService
{
    public AiRecoverySimulationResult Simulate(RouteHealthSummary health, IntelligentRepairPlan plan, AiRecoveryDecision decision)
    {
        if (!health.IsValid || !plan.IsValid || !decision.IsValid)
            return AiRecoverySimulationResult.Empty;

        var issueCategories = health.Issues.GroupBy(x => x.Category).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var scenarios = issueCategories.Where(x => x.Key.Contains("сцен", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Value);
        var dependencies = issueCategories.Where(x => x.Key.Contains("asset", StringComparison.OrdinalIgnoreCase) || x.Key.Contains("blueprint", StringComparison.OrdinalIgnoreCase) || x.Key.Contains("завис", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Value);
        var infrastructure = issueCategories.Where(x => x.Key.Contains("сигнал", StringComparison.OrdinalIgnoreCase) || x.Key.Contains("путь", StringComparison.OrdinalIgnoreCase) || x.Key.Contains("маршрут", StringComparison.OrdinalIgnoreCase)).Sum(x => x.Value);

        var candidates = decision.Candidates ?? Array.Empty<AiRecoveryStrategyCandidate>();
        if (candidates.Count == 0)
        {
            return AiRecoverySimulationResult.NoCandidates;
        }

        var forecasts = candidates.Select(candidate =>
        {
            var projected = Math.Clamp(plan.InitialScore + candidate.ExpectedHealthGain, 0, 100);
            var risk = Math.Clamp(100 - candidate.SafetyScore + (health.CriticalCount * 6) + (candidate.AutomationCoverage > 90 ? 5 : 0), 1, 99);
            var scenarioImpact = Impact(scenarios, candidate.SafetyScore, "Сценарии");
            var dependencyImpact = Impact(dependencies, candidate.SafetyScore, "Зависимости");
            var infrastructureImpact = Impact(infrastructure, candidate.SafetyScore, "Путь и сигналы");
            var recommendation = candidate.Name == decision.SelectedStrategy;
            return new AiRecoverySimulationForecast(candidate.Name, projected, candidate.SuccessProbability, risk,
                scenarioImpact, dependencyImpact, infrastructureImpact, candidate.AutomationCoverage, recommendation);
        }).OrderByDescending(x => x.IsRecommended).ThenByDescending(x => x.SuccessProbability).ToArray();

        if (forecasts.Length == 0)
        {
            return AiRecoverySimulationResult.NoCandidates;
        }

        var selected = forecasts.FirstOrDefault(x => x.IsRecommended)
            ?? forecasts.FirstOrDefault(x => string.Equals(x.StrategyName, decision.SelectedStrategy, StringComparison.OrdinalIgnoreCase))
            ?? forecasts[0];

        var summary = $"Смоделировано вариантов: {forecasts.Length}. Рекомендуемый прогноз: Health {plan.InitialScore}% → {selected.ProjectedHealthScore}%, риск {selected.RiskPercent}%.";
        var warning = selected.RiskPercent >= 30
            ? "Перед запуском рекомендуется проверить шаги с высоким влиянием и сохранить внешнюю копию маршрута."
            : "Прогноз находится в безопасном диапазоне; изменения всё равно будут выполнены транзакционно.";
        return new AiRecoverySimulationResult(true, DateTime.UtcNow, summary, warning, selected.StrategyName, forecasts);
    }

    private static string Impact(int issueCount, int safety, string name)
    {
        if (issueCount == 0) return $"{name}: нейтрально";
        if (safety >= 92) return $"{name}: ожидается улучшение, низкий риск";
        if (safety >= 82) return $"{name}: улучшение с контролем";
        return $"{name}: возможно побочное влияние";
    }
}

public sealed record AiRecoverySimulationForecast(string StrategyName, int ProjectedHealthScore, int SuccessProbability,
    int RiskPercent, string ScenarioImpact, string DependencyImpact, string InfrastructureImpact,
    int AutomationCoverage, bool IsRecommended)
{
    public string DisplayText => $"{(IsRecommended ? "★ " : string.Empty)}{StrategyName} • Health {ProjectedHealthScore}% • успех {SuccessProbability}% • риск {RiskPercent}%\n" +
        $"{ScenarioImpact} • {DependencyImpact} • {InfrastructureImpact} • автоматизация {AutomationCoverage}%";
}

public sealed record AiRecoverySimulationResult(bool IsValid, DateTime SimulatedAtUtc, string Summary, string Warning,
    string RecommendedStrategy, IReadOnlyList<AiRecoverySimulationForecast> Forecasts)
{
    public static AiRecoverySimulationResult Empty { get; } = new(false, DateTime.MinValue,
        "Выберите и проанализируйте маршрут для моделирования.", "Изменения не выполняются во время симуляции.", "—",
        Array.Empty<AiRecoverySimulationForecast>());

    public static AiRecoverySimulationResult NoCandidates { get; } = new(false, DateTime.UtcNow,
        "AI-симуляция не выполнена: подходящие стратегии восстановления отсутствуют.",
        "Маршрут или план ремонта не содержит операций, для которых можно построить безопасный прогноз.", "—",
        Array.Empty<AiRecoverySimulationForecast>());
}
