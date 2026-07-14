using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC34.5: движок интеллектуального подбора замен для недостающих объектов.
/// Движок не изменяет файлы маршрута: он только ранжирует кандидатов из индекса Assets
/// и заполняет карточку решения для последующей проверки оператором.
/// </summary>
public sealed class IntelligentReplacementRecommendationEngineService
{
    public IntelligentReplacementRecommendationSummary Build(IReadOnlyCollection<AssetItem> missingAssets, AssetDatabaseIndex index)
    {
        var summary = new IntelligentReplacementRecommendationSummary
        {
            GeneratedAtUtc = DateTime.UtcNow,
            MissingAssetCount = missingAssets?.Count ?? 0,
            IndexedBlueprintCount = index?.Summary.IndexedBlueprints ?? 0
        };

        if (missingAssets is null || missingAssets.Count == 0 || index is null || index.Entries.Count == 0)
        {
            summary.CommercialStatus = "Нет данных для подбора замен";
            summary.Summary = "Запустите сканирование маршрута и убедитесь, что индекс Assets построен.";
            return summary;
        }

        var candidates = index.Entries.Values
            .DistinctBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var missing in missingAssets)
        {
            var ranked = candidates
                .Select(candidate => ScoreCandidate(missing, candidate))
                .Where(x => x.Score >= 28)
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.ProviderProductScore)
                .ThenBy(x => x.Candidate.Blueprint, StringComparer.OrdinalIgnoreCase)
                .Take(5)
                .ToList();

            var best = ranked.FirstOrDefault();
            if (best is null)
            {
                ApplyNoCandidate(missing);
                summary.NoCandidateCount++;
                continue;
            }

            ApplyCandidate(missing, best, ranked);
            summary.Recommendations.Add(BuildRecommendationItem(missing, best, ranked));

            if (best.Score >= 82) summary.StrongCandidateCount++;
            else if (best.Score >= 62) summary.ProbableCandidateCount++;
            else summary.ReviewCandidateCount++;
        }

        summary.RecommendedCount = summary.Recommendations.Count;
        summary.AverageScore = summary.Recommendations.Count == 0
            ? 0
            : Math.Round(summary.Recommendations.Average(x => x.Score), 1);
        summary.ReadinessScore = BuildReadinessScore(summary);
        summary.CommercialStatus = BuildCommercialStatus(summary);
        summary.Summary = BuildSummary(summary);
        return summary;
    }

    private static ReplacementCandidateScore ScoreCandidate(AssetItem missing, AssetIndexEntry candidate)
    {
        var missingProvider = Normalize(missing.Provider);
        var missingProduct = Normalize(missing.Product);
        var missingType = Normalize(missing.Type);
        var missingBlueprint = NormalizeBlueprint(missing.Blueprint);
        var missingName = NormalizeBlueprint(string.IsNullOrWhiteSpace(missing.Name) ? missing.Blueprint : missing.Name);
        var candidateProvider = Normalize(candidate.Provider);
        var candidateProduct = Normalize(candidate.Product);
        var candidateType = Normalize(candidate.Type);
        var candidateBlueprint = NormalizeBlueprint(candidate.Blueprint);

        var score = 0;
        var providerProductScore = 0;
        var reasons = new List<string>();

        if (!string.IsNullOrWhiteSpace(missingProvider) && missingProvider == candidateProvider)
        {
            score += 30;
            providerProductScore += 30;
            reasons.Add("совпал поставщик");
        }

        if (!string.IsNullOrWhiteSpace(missingProduct) && missingProduct == candidateProduct)
        {
            score += 25;
            providerProductScore += 25;
            reasons.Add("совпал продукт");
        }

        if (!string.IsNullOrWhiteSpace(missingType) && missingType == candidateType)
        {
            score += 15;
            reasons.Add("совпал тип");
        }
        else if (LooksCompatibleType(missingType, candidateType))
        {
            score += 9;
            reasons.Add("тип совместим");
        }

        var missingFile = NormalizeFileName(missingBlueprint);
        var candidateFile = NormalizeFileName(candidateBlueprint);
        if (!string.IsNullOrWhiteSpace(missingFile) && missingFile == candidateFile)
        {
            score += 22;
            reasons.Add("совпало имя файла");
        }
        else
        {
            var nameScore = BuildTokenOverlapScore(missingFile + " " + missingName, candidateFile + " " + candidateBlueprint);
            if (nameScore >= 12)
            {
                score += nameScore;
                reasons.Add("похожие токены имени");
            }
        }

        if (SameParentFolder(missingBlueprint, candidateBlueprint))
        {
            score += 8;
            reasons.Add("похожая папка Blueprint");
        }

        if (string.IsNullOrWhiteSpace(missing.Provider) && string.IsNullOrWhiteSpace(missing.Product) && score > 0)
        {
            score = Math.Max(0, score - 12);
            reasons.Add("Provider/Product нужно подтвердить");
        }

        return new ReplacementCandidateScore(candidate, Math.Min(100, score), providerProductScore, string.Join("; ", reasons.Distinct(StringComparer.OrdinalIgnoreCase)));
    }

    private static void ApplyCandidate(AssetItem missing, ReplacementCandidateScore best, IReadOnlyList<ReplacementCandidateScore> ranked)
    {
        var candidate = best.Candidate;
        missing.ReplacementProvider = candidate.Provider;
        missing.ReplacementProduct = candidate.Product;
        missing.ReplacementBlueprint = candidate.Blueprint;
        missing.ReplacementPath = candidate.Path;
        missing.ReplacementScore = best.Score;
        missing.ReplacementConfidence = BuildConfidence(best.Score);
        missing.ReplacementReason = string.IsNullOrWhiteSpace(best.Reason) ? "кандидат найден в индексе Assets" : best.Reason;
        missing.ReplacementCandidates = string.Join("; ", ranked.Select(x => FormatCandidateTitle(x.Candidate, x.Score)));
        missing.ReplacementAction = best.Score >= 82
            ? "Можно готовить безопасную замену после контрольной проверки в симуляторе."
            : best.Score >= 62
                ? "Рекомендуется ручная проверка кандидата перед заменой."
                : "Кандидат слабый: используйте только как подсказку для поиска пакета.";

        missing.RecoveryAction = "Возможная замена: " + FormatCandidateTitle(candidate, best.Score) + ". " + missing.ReplacementAction;
    }

    private static void ApplyNoCandidate(AssetItem missing)
    {
        missing.ReplacementProvider = string.Empty;
        missing.ReplacementProduct = string.Empty;
        missing.ReplacementBlueprint = string.Empty;
        missing.ReplacementPath = string.Empty;
        missing.ReplacementScore = 0;
        missing.ReplacementConfidence = "Нет кандидата";
        missing.ReplacementReason = "в индексе Assets не найдено достаточно похожих Blueprint";
        missing.ReplacementCandidates = string.Empty;
        missing.ReplacementAction = "Проверьте установку исходного пакета или добавьте библиотеку поставщика в Assets.";
        missing.RecoveryAction = missing.ReplacementAction;
    }

    private static ReplacementRecommendationItem BuildRecommendationItem(AssetItem missing, ReplacementCandidateScore best, IReadOnlyList<ReplacementCandidateScore> ranked)
    {
        var candidate = best.Candidate;
        return new ReplacementRecommendationItem
        {
            MissingProvider = missing.Provider,
            MissingProduct = missing.Product,
            MissingBlueprint = string.IsNullOrWhiteSpace(missing.Blueprint) ? missing.Name : missing.Blueprint,
            ReplacementProvider = candidate.Provider,
            ReplacementProduct = candidate.Product,
            ReplacementBlueprint = candidate.Blueprint,
            ReplacementPath = candidate.Path,
            Score = best.Score,
            Confidence = BuildConfidence(best.Score),
            Reason = best.Reason,
            AlternativeCandidates = string.Join("; ", ranked.Skip(1).Select(x => FormatCandidateTitle(x.Candidate, x.Score)))
        };
    }

    private static int BuildReadinessScore(IntelligentReplacementRecommendationSummary summary)
    {
        if (summary.MissingAssetCount <= 0) return 0;
        var coverage = 100.0 * summary.RecommendedCount / Math.Max(1, summary.MissingAssetCount);
        var quality = summary.AverageScore;
        return (int)Math.Round(Math.Min(100, coverage * 0.55 + quality * 0.45));
    }

    private static string BuildCommercialStatus(IntelligentReplacementRecommendationSummary summary)
    {
        if (summary.MissingAssetCount == 0) return "Нет недостающих объектов";
        if (summary.StrongCandidateCount > 0 && summary.ReadinessScore >= 75) return "Готово к операторской проверке замен";
        if (summary.RecommendedCount > 0) return "Есть кандидаты для ручной проверки";
        return "Требуется установка исходных пакетов";
    }

    private static string BuildSummary(IntelligentReplacementRecommendationSummary summary)
    {
        return $"Подбор замен: {summary.RecommendedCount:N0} из {summary.MissingAssetCount:N0}; сильных: {summary.StrongCandidateCount:N0}; вероятных: {summary.ProbableCandidateCount:N0}; на проверку: {summary.ReviewCandidateCount:N0}; без кандидата: {summary.NoCandidateCount:N0}; готовность: {summary.ReadinessScore:N0}/100.";
    }

    private static string BuildConfidence(int score) => score >= 82 ? "Высокая" : score >= 62 ? "Средняя" : score > 0 ? "Низкая" : "Нет кандидата";

    private static string FormatCandidateTitle(AssetIndexEntry candidate, int score)
    {
        var package = string.IsNullOrWhiteSpace(candidate.Product) ? candidate.Provider : candidate.Provider + " / " + candidate.Product;
        return package + " → " + candidate.Blueprint + " (" + score.ToString("N0") + "/100)";
    }

    private static bool LooksCompatibleType(string left, string right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        if (left.Contains("scenery") && right.Contains("scenery")) return true;
        if (left.Contains("loft") && right.Contains("loft")) return true;
        if (left.Contains("track") && right.Contains("track")) return true;
        if (left.Contains("signal") && right.Contains("signal")) return true;
        if (left.Contains("engine") && right.Contains("engine")) return true;
        if (left.Contains("wagon") && right.Contains("wagon")) return true;
        return false;
    }

    private static int BuildTokenOverlapScore(string left, string right)
    {
        var leftTokens = Tokenize(left).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rightTokens = Tokenize(right).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (leftTokens.Count == 0 || rightTokens.Count == 0) return 0;
        var overlap = leftTokens.Count(rightTokens.Contains);
        var ratio = (double)overlap / Math.Max(leftTokens.Count, rightTokens.Count);
        return (int)Math.Round(Math.Min(18, ratio * 18));
    }

    private static IEnumerable<string> Tokenize(string value)
    {
        return Normalize(value)
            .Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => x.Length >= 3 && x != "bin" && x != "xml" && x != "assets" && x != "railworks");
    }

    private static bool SameParentFolder(string left, string right)
    {
        var leftFolder = Normalize(Path.GetDirectoryName(left.Replace('/', Path.DirectorySeparatorChar)) ?? string.Empty);
        var rightFolder = Normalize(Path.GetDirectoryName(right.Replace('/', Path.DirectorySeparatorChar)) ?? string.Empty);
        return !string.IsNullOrWhiteSpace(leftFolder) && leftFolder == rightFolder;
    }

    private static string NormalizeFileName(string value)
    {
        var file = Path.GetFileName(value?.Replace('/', Path.DirectorySeparatorChar) ?? string.Empty);
        return Normalize(Path.ChangeExtension(file, null) ?? file);
    }

    private static string NormalizeBlueprint(string value) => Normalize((value ?? string.Empty).Replace('/', '\\'));

    private static string Normalize(string value)
    {
        var chars = (value ?? string.Empty).Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
        var result = new string(chars).Trim('_');
        while (result.Contains("__", StringComparison.Ordinal)) result = result.Replace("__", "_", StringComparison.Ordinal);
        return result;
    }

    private sealed record ReplacementCandidateScore(AssetIndexEntry Candidate, int Score, int ProviderProductScore, string Reason);
}

public sealed class IntelligentReplacementRecommendationSummary
{
    public DateTime GeneratedAtUtc { get; set; }
    public int MissingAssetCount { get; set; }
    public int IndexedBlueprintCount { get; set; }
    public int RecommendedCount { get; set; }
    public int StrongCandidateCount { get; set; }
    public int ProbableCandidateCount { get; set; }
    public int ReviewCandidateCount { get; set; }
    public int NoCandidateCount { get; set; }
    public double AverageScore { get; set; }
    public int ReadinessScore { get; set; }
    public string CommercialStatus { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public List<ReplacementRecommendationItem> Recommendations { get; set; } = new();
}

public sealed class ReplacementRecommendationItem
{
    public string MissingProvider { get; set; } = string.Empty;
    public string MissingProduct { get; set; } = string.Empty;
    public string MissingBlueprint { get; set; } = string.Empty;
    public string ReplacementProvider { get; set; } = string.Empty;
    public string ReplacementProduct { get; set; } = string.Empty;
    public string ReplacementBlueprint { get; set; } = string.Empty;
    public string ReplacementPath { get; set; } = string.Empty;
    public int Score { get; set; }
    public string Confidence { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string AlternativeCandidates { get; set; } = string.Empty;
}
