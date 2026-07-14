using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace RailWorksStudio.Core.Application;

/// <summary>RC38.3: produces transparent, auditable explanations for AI recovery decisions.</summary>
public sealed class AiRecoveryExplainabilityService
{
    public AiRecoveryExplanation Build(RouteHealthSummary health, IntelligentRepairPlan plan, AiRecoveryDecision decision, AiExplanationDetail detail)
    {
        if (!decision.IsValid)
        {
            return AiRecoveryExplanation.Empty;
        }

        var selected = decision.Candidates.FirstOrDefault(x => string.Equals(x.Name, decision.SelectedStrategy, StringComparison.Ordinal))
                       ?? decision.Candidates.FirstOrDefault();
        if (selected is null)
        {
            return new AiRecoveryExplanation(true, decision.SelectedStrategy, decision.Confidence,
                "Решение сформировано без альтернатив: изменение файлов не требуется.",
                Array.Empty<AiDecisionFactor>(), Array.Empty<AiRejectedAlternative>(), detail);
        }

        var critical = health.Issues.Count(x => x.Priority == "Критический");
        var high = health.Issues.Count(x => x.Priority == "Высокий");
        var manual = plan.Steps.Count(x => !x.CanRunAutomatically);
        var factors = new List<AiDecisionFactor>
        {
            Factor("Безопасность", selected.SafetyScore, 38, selected.SafetyScore >= 90 ? "Высокая защита маршрута" : "Требуется дополнительный контроль"),
            Factor("Вероятность успеха", selected.SuccessProbability, 36, $"Прогноз успешного выполнения: {selected.SuccessProbability}%"),
            Factor("Ожидаемое улучшение", Math.Min(100, selected.ExpectedHealthGain * 5), 16, $"Прогноз Health Score: +{selected.ExpectedHealthGain}"),
            Factor("Автоматизация", selected.AutomationCoverage, 10, $"Автоматически покрывается {selected.AutomationCoverage}% шагов"),
            new("Критические проблемы", critical == 0 ? 100 : Math.Max(0, 100 - critical * 20), critical > 0 ? -14 : 0,
                critical == 0 ? "Критические проблемы отсутствуют" : $"Обнаружено критических проблем: {critical}"),
            new("Ручная проверка", manual == 0 ? 100 : Math.Max(0, 100 - manual * 12), selected.RequiresConfirmation ? -4 : 2,
                manual == 0 ? "Все шаги допускают автоматизацию" : $"Шагов с подтверждением: {manual}"),
            new("Накопленный опыт", 50 + selected.ExperienceAdjustment, selected.ExperienceAdjustment,
                selected.ExperienceSamples > 0 ? $"Учтено запусков: {selected.ExperienceSamples}" : "Используется базовая безопасная модель")
        };

        var rejected = decision.Candidates
            .Where(x => !string.Equals(x.Name, selected.Name, StringComparison.Ordinal))
            .Select(x => new AiRejectedAlternative(x.Name, x.DecisionScore,
                BuildRejectionReason(selected, x, critical, high)))
            .OrderByDescending(x => x.Score)
            .ToArray();

        var summary = detail switch
        {
            AiExplanationDetail.Brief => $"Выбрана стратегия «{selected.Name}»: лучший итоговый AI-рейтинг {selected.DecisionScore}% при безопасности {selected.SafetyScore}%.",
            AiExplanationDetail.Extended => BuildExtendedSummary(selected, factors, rejected, critical, high),
            _ => $"«{selected.Name}» получила лучший баланс безопасности, вероятности успеха и ожидаемого эффекта. " +
                 $"AI-рейтинг {selected.DecisionScore}%, безопасность {selected.SafetyScore}%, успех {selected.SuccessProbability}%, Health +{selected.ExpectedHealthGain}."
        };

        return new AiRecoveryExplanation(true, selected.Name, decision.Confidence, summary, factors, rejected, detail);
    }

    public string ExportHtml(AiRecoveryExplanation explanation, string routeName, string outputPath)
    {
        var html = new StringBuilder();
        html.AppendLine("<!doctype html><html lang=\"ru\"><head><meta charset=\"utf-8\"><title>RailWorks Studio — AI Decision Transparency</title>");
        html.AppendLine("<style>body{font-family:Segoe UI,Arial;background:#0b1523;color:#e8edf4;margin:32px}h1,h2{color:#8cc8ff}.card{background:#101d2d;border:1px solid #345879;border-radius:10px;padding:16px;margin:12px 0}table{border-collapse:collapse;width:100%}th,td{border-bottom:1px solid #29445f;padding:9px;text-align:left}.good{color:#78d89b}.warn{color:#ffb454}</style></head><body>");
        html.AppendLine($"<h1>Обоснование AI-решения</h1><div class=\"card\"><b>Маршрут:</b> {WebUtility.HtmlEncode(routeName)}<br><b>Стратегия:</b> {WebUtility.HtmlEncode(explanation.SelectedStrategy)}<br><b>Уверенность:</b> {explanation.Confidence}%<p>{WebUtility.HtmlEncode(explanation.Summary)}</p></div>");
        html.AppendLine("<h2>Факторы решения</h2><table><tr><th>Фактор</th><th>Значение</th><th>Вклад</th><th>Обоснование</th></tr>");
        foreach (var factor in explanation.Factors)
            html.AppendLine($"<tr><td>{WebUtility.HtmlEncode(factor.Name)}</td><td>{factor.Value}%</td><td>{factor.Contribution:+#;-#;0}</td><td>{WebUtility.HtmlEncode(factor.Reason)}</td></tr>");
        html.AppendLine("</table><h2>Отклонённые альтернативы</h2>");
        foreach (var alt in explanation.RejectedAlternatives)
            html.AppendLine($"<div class=\"card\"><b>{WebUtility.HtmlEncode(alt.Name)}</b> — {alt.Score}%<p>{WebUtility.HtmlEncode(alt.Reason)}</p></div>");
        html.AppendLine($"<p>Сформировано RailWorks Studio RC38.3: {DateTime.Now:dd.MM.yyyy HH:mm:ss}</p></body></html>");
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
        File.WriteAllText(outputPath, html.ToString(), new UTF8Encoding(false));
        return outputPath;
    }

    private static AiDecisionFactor Factor(string name, int value, int weight, string reason) =>
        new(name, value, (int)Math.Round(value * weight / 100.0), reason);

    private static string BuildRejectionReason(AiRecoveryStrategyCandidate selected, AiRecoveryStrategyCandidate alternative, int critical, int high)
    {
        var reasons = new List<string>();
        if (alternative.SafetyScore < selected.SafetyScore) reasons.Add($"безопасность ниже на {selected.SafetyScore - alternative.SafetyScore} п.п.");
        if (alternative.SuccessProbability < selected.SuccessProbability) reasons.Add($"вероятность успеха ниже на {selected.SuccessProbability - alternative.SuccessProbability} п.п.");
        if (alternative.DecisionScore < selected.DecisionScore) reasons.Add($"AI-рейтинг ниже на {selected.DecisionScore - alternative.DecisionScore} п.п.");
        if (critical > 0 && alternative.SafetyScore < 90) reasons.Add("неприемлема при наличии критических проблем");
        if (high > 0 && alternative.RequiresConfirmation) reasons.Add("требует дополнительного подтверждения для проблем высокого приоритета");
        return reasons.Count == 0 ? "Альтернатива близка по качеству, но не превысила итоговый рейтинг выбранной стратегии." : string.Join("; ", reasons) + ".";
    }

    private static string BuildExtendedSummary(AiRecoveryStrategyCandidate selected, IReadOnlyList<AiDecisionFactor> factors,
        IReadOnlyList<AiRejectedAlternative> rejected, int critical, int high)
    {
        var strongest = factors.OrderByDescending(x => x.Contribution).Take(3).Select(x => x.Name);
        return $"Выбрана стратегия «{selected.Name}». Главные положительные факторы: {string.Join(", ", strongest)}. " +
               $"Состояние маршрута: критических проблем {critical}, высокого приоритета {high}. " +
               $"Сравнено альтернатив: {rejected.Count}. Решение сохраняет транзакционную защиту, резервное копирование и возможность отката.";
    }
}

public enum AiExplanationDetail { Brief, Standard, Extended }

public sealed record AiDecisionFactor(string Name, int Value, int Contribution, string Reason)
{
    public string DisplayText => $"{Name}: {Value}% • вклад {Contribution:+#;-#;0}\n{Reason}";
}

public sealed record AiRejectedAlternative(string Name, int Score, string Reason)
{
    public string DisplayText => $"{Name} • рейтинг {Score}%\nПричина отклонения: {Reason}";
}

public sealed record AiRecoveryExplanation(bool IsValid, string SelectedStrategy, int Confidence, string Summary,
    IReadOnlyList<AiDecisionFactor> Factors, IReadOnlyList<AiRejectedAlternative> RejectedAlternatives, AiExplanationDetail Detail)
{
    public static AiRecoveryExplanation Empty { get; } = new(false, "Ожидание анализа", 0,
        "Выполните анализ маршрута для построения объяснения AI-решения.", Array.Empty<AiDecisionFactor>(),
        Array.Empty<AiRejectedAlternative>(), AiExplanationDetail.Standard);
}
