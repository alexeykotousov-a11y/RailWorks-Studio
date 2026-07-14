using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// RC38.1: persistent local recovery experience. Stores compact, non-sensitive
/// outcomes and converts them into bounded confidence adjustments for AI strategy selection.
/// </summary>
public sealed class AiRecoveryExperienceService
{
    private readonly string _storePath;
    private readonly object _sync = new();
    private AiRecoveryExperienceStore _store;

    public AiRecoveryExperienceService(string? storePath = null)
    {
        _storePath = storePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RailWorksStudio", "Knowledge", "recovery-experience.json");
        _store = Load();
    }

    public AiRecoveryExperienceProfile GetProfile(string strategyName)
    {
        lock (_sync)
        {
            var matching = _store.Entries
                .Where(e => string.Equals(e.StrategyName, strategyName, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (matching.Length == 0) return AiRecoveryExperienceProfile.Empty(strategyName);

            var successes = matching.Count(e => e.Success);
            var averageGain = matching.Average(e => e.HealthGain);
            var averageDuration = matching.Average(e => e.DurationSeconds);
            var successRate = successes * 100d / matching.Length;
            // Learning is deliberately bounded so historical experience cannot override safety rules.
            var adjustment = Math.Clamp((int)Math.Round((successRate - 70d) / 8d + averageGain / 8d), -8, 10);
            return new AiRecoveryExperienceProfile(strategyName, matching.Length, successes, successRate,
                averageGain, averageDuration, adjustment, matching.Max(e => e.CompletedUtc));
        }
    }

    public AiRecoveryKnowledgeSnapshot GetSnapshot()
    {
        lock (_sync)
        {
            var profiles = _store.Entries.Select(e => e.StrategyName).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(GetProfile).OrderByDescending(p => p.SampleCount).ToArray();
            return new AiRecoveryKnowledgeSnapshot(_store.Entries.Count, profiles,
                _store.Entries.Count == 0 ? DateTime.MinValue : _store.Entries.Max(e => e.CompletedUtc));
        }
    }

    public void RecordOutcome(string strategyName, bool success, int healthBefore, int healthAfter,
        int failedSteps, TimeSpan duration, string routeFingerprint)
    {
        if (string.IsNullOrWhiteSpace(strategyName)) return;
        lock (_sync)
        {
            _store.Entries.Add(new AiRecoveryExperienceEntry(
                Guid.NewGuid().ToString("N"), strategyName.Trim(), success,
                Math.Clamp(healthBefore, 0, 100), Math.Clamp(healthAfter, 0, 100),
                Math.Max(0, failedSteps), Math.Max(0, duration.TotalSeconds),
                DateTime.UtcNow, routeFingerprint ?? string.Empty));
            // Keep the local knowledge file small and biased toward recent real outcomes.
            _store.Entries = _store.Entries.OrderByDescending(e => e.CompletedUtc).Take(500).ToList();
            Save();
        }
    }

    private AiRecoveryExperienceStore Load()
    {
        try
        {
            if (!File.Exists(_storePath)) return new AiRecoveryExperienceStore();
            return JsonSerializer.Deserialize<AiRecoveryExperienceStore>(File.ReadAllText(_storePath))
                   ?? new AiRecoveryExperienceStore();
        }
        catch { return new AiRecoveryExperienceStore(); }
    }

    private void Save()
    {
        var directory = Path.GetDirectoryName(_storePath);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        var temp = _storePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_store, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, _storePath, true);
    }
}

public sealed class AiRecoveryExperienceStore
{
    public List<AiRecoveryExperienceEntry> Entries { get; set; } = new();
}

public sealed record AiRecoveryExperienceEntry(string Id, string StrategyName, bool Success,
    int HealthBefore, int HealthAfter, int FailedSteps, double DurationSeconds,
    DateTime CompletedUtc, string RouteFingerprint)
{
    public int HealthGain => HealthAfter - HealthBefore;
}

public sealed record AiRecoveryExperienceProfile(string StrategyName, int SampleCount, int SuccessCount,
    double SuccessRate, double AverageHealthGain, double AverageDurationSeconds,
    int ConfidenceAdjustment, DateTime LastCompletedUtc)
{
    public static AiRecoveryExperienceProfile Empty(string strategy) =>
        new(strategy, 0, 0, 0, 0, 0, 0, DateTime.MinValue);
}

public sealed record AiRecoveryKnowledgeSnapshot(int TotalOutcomes,
    IReadOnlyList<AiRecoveryExperienceProfile> Profiles, DateTime LastLearningUtc)
{
    public string Summary => TotalOutcomes == 0
        ? "Опыт ещё не накоплен — используются базовые безопасные правила."
        : $"Локальный опыт: {TotalOutcomes} восстановлений • стратегий: {Profiles.Count} • последнее обучение: {LastLearningUtc.ToLocalTime():dd.MM.yyyy HH:mm}";
}
