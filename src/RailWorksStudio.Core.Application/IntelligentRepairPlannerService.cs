using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.Core.Application;

public sealed class IntelligentRepairPlannerService
{
    public IntelligentRepairPlan Build(RouteHealthSummary health)
    {
        if (!health.IsValid)
        {
            return IntelligentRepairPlan.Empty;
        }

        var actionable = health.Issues
            .Where(issue => issue.Penalty > 0)
            .OrderByDescending(issue => PriorityRank(issue.Priority))
            .ThenByDescending(issue => issue.Penalty)
            .ToArray();

        if (actionable.Length == 0)
        {
            return new IntelligentRepairPlan(
                true,
                health.HealthScore,
                health.HealthScore,
                0,
                "Маршрут не требует структурного ремонта",
                "Очередь пуста: быстрый анализ не обнаружил проблем, требующих восстановления.",
                Array.Empty<IntelligentRepairStep>());
        }

        var steps = new List<IntelligentRepairStep>();
        var order = 1;
        var projectedScore = health.HealthScore;

        steps.Add(new IntelligentRepairStep(
            order++,
            "Безопасность",
            "Высокий",
            "Создать контрольную точку и проверить доступность папки маршрута",
            "Автоматически",
            "1–2 мин",
            0,
            projectedScore,
            true));

        foreach (var group in actionable.GroupBy(issue => issue.Category))
        {
            var groupPenalty = group.Sum(issue => issue.Penalty);
            projectedScore = Math.Clamp(projectedScore + groupPenalty, 0, 100);
            var priority = group.OrderByDescending(issue => PriorityRank(issue.Priority)).First().Priority;
            var automatic = group.All(issue => IsAutomaticCandidate(issue.Category));
            var description = string.Join("; ", group.Select(issue => issue.Problem));
            var action = string.Join("; ", group.Select(issue => issue.RecommendedAction).Distinct());

            steps.Add(new IntelligentRepairStep(
                order++,
                group.Key,
                priority,
                description + " → " + action,
                automatic ? "Автоматически" : "С подтверждением",
                EstimateDuration(group.Count(), automatic),
                groupPenalty,
                projectedScore,
                automatic));
        }

        steps.Add(new IntelligentRepairStep(
            order,
            "Проверка",
            "Средний",
            "Повторно проанализировать структуру, зависимости и итоговый Route Health Score",
            "Автоматически",
            "1–3 мин",
            0,
            projectedScore,
            true));

        var automaticCount = steps.Count(step => step.CanRunAutomatically);
        var manualCount = steps.Count - automaticCount;
        var totalMinutes = Math.Max(3, actionable.Length * 2 + 3);

        return new IntelligentRepairPlan(
            true,
            health.HealthScore,
            projectedScore,
            steps.Count,
            $"{steps.Count} шагов • автоматически {automaticCount} • с подтверждением {manualCount}",
            $"Ожидаемый рост состояния: {health.HealthScore}% → {projectedScore}% • ориентировочно {totalMinutes}–{totalMinutes + 5} мин",
            steps);
    }

    private static bool IsAutomaticCandidate(string category) => category switch
    {
        "Blueprint" => true,
        "Сценарии" => true,
        "Объекты окружения" => true,
        _ => false
    };

    private static string EstimateDuration(int issueCount, bool automatic)
    {
        var min = Math.Max(1, issueCount);
        var max = min + (automatic ? 2 : 4);
        return $"{min}–{max} мин";
    }

    private static int PriorityRank(string priority) => priority switch
    {
        "Критический" => 4,
        "Высокий" => 3,
        "Средний" => 2,
        "Низкий" => 1,
        _ => 0
    };
}

public sealed record IntelligentRepairStep(
    int Order,
    string Category,
    string Priority,
    string Description,
    string ExecutionMode,
    string EstimatedDuration,
    int ScoreGain,
    int ProjectedScore,
    bool CanRunAutomatically)
{
    public string DisplayText =>
        $"{Order}. [{Priority}] {Category} • {ExecutionMode} • {EstimatedDuration}\n{Description}\nПрогноз: +{ScoreGain}% → {ProjectedScore}%";
}

public sealed record IntelligentRepairPlan(
    bool IsValid,
    int InitialScore,
    int ProjectedScore,
    int StepCount,
    string Summary,
    string Forecast,
    IReadOnlyList<IntelligentRepairStep> Steps)
{
    public static IntelligentRepairPlan Empty { get; } = new(
        false,
        0,
        0,
        0,
        "Выберите маршрут для построения плана ремонта.",
        "—",
        Array.Empty<IntelligentRepairStep>());
}
