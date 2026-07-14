using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC38.1: evaluates alternative recovery strategies and selects the safest plan
/// using route health, repair-plan impact, automation coverage and transaction risk.
/// </summary>
public sealed class AiRecoveryDecisionEngineService
{
    private readonly AiRecoveryExperienceService? _experience;

    public AiRecoveryDecisionEngineService(AiRecoveryExperienceService? experience = null)
    {
        _experience = experience;
    }

    public AiRecoveryDecision Evaluate(RouteHealthSummary health, IntelligentRepairPlan plan)
    {
        if (!health.IsValid || !plan.IsValid)
        {
            return AiRecoveryDecision.Empty;
        }

        var actionable = plan.Steps.Where(step => step.ScoreGain > 0).ToArray();
        if (actionable.Length == 0)
        {
            return new AiRecoveryDecision(
                true,
                "Наблюдение без вмешательства",
                100,
                "Маршрут не содержит проблем, требующих изменения файлов.",
                "Повторный анализ и контроль целостности",
                Array.Empty<AiRecoveryStrategyCandidate>());
        }

        var automaticShare = actionable.Count(step => step.CanRunAutomatically) / (double)actionable.Length;
        var criticalCount = health.Issues.Count(issue => issue.Priority == "Критический");
        var highCount = health.Issues.Count(issue => issue.Priority == "Высокий");
        var riskPressure = Math.Clamp(criticalCount * 18 + highCount * 8, 0, 60);
        var projectedGain = Math.Max(0, plan.ProjectedScore - plan.InitialScore);

        var candidates = new List<AiRecoveryStrategyCandidate>
        {
            BuildCandidate(
                "Консервативное восстановление",
                "Только действия с высокой уверенностью; спорные изменения требуют подтверждения.",
                success: 94 - riskPressure / 4,
                safety: 98,
                impact: Math.Max(1, (int)Math.Round(projectedGain * 0.62)),
                automation: Math.Max(35, (int)Math.Round(automaticShare * 100 * 0.75)),
                requiresConfirmation: true),
            BuildCandidate(
                "Сбалансированное AI-восстановление",
                "Автоматические безопасные шаги выполняются сразу, остальные проходят через подтверждение и транзакционный контроль.",
                success: 88 - riskPressure / 5 + (int)Math.Round(automaticShare * 5),
                safety: 92,
                impact: projectedGain,
                automation: (int)Math.Round(automaticShare * 100),
                requiresConfirmation: actionable.Any(step => !step.CanRunAutomatically)),
            BuildCandidate(
                "Максимальное автоматическое восстановление",
                "Максимум действий выполняется без пауз; применяется только при низком риске и высокой уверенности.",
                success: 78 - riskPressure / 3 + (int)Math.Round(automaticShare * 8),
                safety: 78,
                impact: Math.Min(100 - plan.InitialScore, projectedGain + Math.Max(1, projectedGain / 5)),
                automation: Math.Min(100, 75 + (int)Math.Round(automaticShare * 25)),
                requiresConfirmation: false)
        };

        var ranked = candidates
            .Select(candidate =>
            {
                var profile = _experience?.GetProfile(candidate.Name) ?? AiRecoveryExperienceProfile.Empty(candidate.Name);
                return candidate with
                {
                    ExperienceAdjustment = profile.ConfidenceAdjustment,
                    ExperienceSamples = profile.SampleCount,
                    DecisionScore = Math.Clamp(CalculateDecisionScore(candidate, criticalCount, health.HealthScore) + profile.ConfidenceAdjustment, 0, 100)
                };
            })
            .OrderByDescending(candidate => candidate.DecisionScore)
            .ThenByDescending(candidate => candidate.SafetyScore)
            .ToArray();

        var selected = ranked[0];
        var confidence = Math.Clamp(selected.DecisionScore, 0, 100);
        var explanation = BuildExplanation(selected, ranked.Skip(1).FirstOrDefault(), criticalCount, highCount, automaticShare);
        var nextAction = selected.RequiresConfirmation
            ? "Проверить шаги с подтверждением и запустить очередь"
            : "Запустить выбранную стратегию через безопасный Recovery pipeline";

        return new AiRecoveryDecision(
            true,
            selected.Name,
            confidence,
            explanation,
            nextAction,
            ranked);
    }

    private static AiRecoveryStrategyCandidate BuildCandidate(
        string name,
        string description,
        int success,
        int safety,
        int impact,
        int automation,
        bool requiresConfirmation) => new(
            name,
            description,
            Math.Clamp(success, 1, 99),
            Math.Clamp(safety, 1, 100),
            Math.Max(0, impact),
            Math.Clamp(automation, 0, 100),
            requiresConfirmation,
            0,
            0,
            0);

    private static int CalculateDecisionScore(AiRecoveryStrategyCandidate candidate, int criticalCount, int currentHealth)
    {
        var riskPenalty = criticalCount > 0 && candidate.SafetyScore < 90 ? 14 : 0;
        var lowHealthSafetyBonus = currentHealth < 55 && candidate.SafetyScore >= 90 ? 6 : 0;
        var score = candidate.SuccessProbability * 0.36
                    + candidate.SafetyScore * 0.38
                    + Math.Min(100, candidate.ExpectedHealthGain * 5) * 0.16
                    + candidate.AutomationCoverage * 0.10
                    - riskPenalty
                    + lowHealthSafetyBonus;
        return Math.Clamp((int)Math.Round(score), 0, 100);
    }

    private static string BuildExplanation(
        AiRecoveryStrategyCandidate selected,
        AiRecoveryStrategyCandidate? alternative,
        int criticalCount,
        int highCount,
        double automaticShare)
    {
        var riskText = criticalCount > 0
            ? $"обнаружено критических проблем: {criticalCount}"
            : highCount > 0
                ? $"проблем высокого приоритета: {highCount}"
                : "критические риски не обнаружены";
        var alternativeText = alternative is null
            ? string.Empty
            : $" Ближайшая альтернатива — «{alternative.Name}» ({alternative.DecisionScore}%).";
        return $"Выбрано по совокупности безопасности {selected.SafetyScore}%, вероятности успеха {selected.SuccessProbability}% и покрытия автоматизацией {selected.AutomationCoverage}%. " +
               $"Причина: {riskText}; безопасно автоматизируется {Math.Round(automaticShare * 100)}% ремонтных шагов.{alternativeText}";
    }
}

public sealed record AiRecoveryStrategyCandidate(
    string Name,
    string Description,
    int SuccessProbability,
    int SafetyScore,
    int ExpectedHealthGain,
    int AutomationCoverage,
    bool RequiresConfirmation,
    int DecisionScore,
    int ExperienceAdjustment,
    int ExperienceSamples)
{
    public string DisplayText =>
        $"{Name} • AI-рейтинг {DecisionScore}%\n" +
        $"Успех {SuccessProbability}% • безопасность {SafetyScore}% • автоматизация {AutomationCoverage}% • Health +{ExpectedHealthGain}%\n" +
        (ExperienceSamples > 0 ? $"Опыт: {ExperienceSamples} запусков • поправка {ExperienceAdjustment:+#;-#;0}%\n" : "Опыт: базовая модель\n") +
        Description;
}

public sealed record AiRecoveryDecision(
    bool IsValid,
    string SelectedStrategy,
    int Confidence,
    string Explanation,
    string RecommendedNextAction,
    IReadOnlyList<AiRecoveryStrategyCandidate> Candidates)
{
    public static AiRecoveryDecision Empty { get; } = new(
        false,
        "Ожидание анализа",
        0,
        "Выберите маршрут и выполните анализ для принятия AI-решения.",
        "—",
        Array.Empty<AiRecoveryStrategyCandidate>());
}
