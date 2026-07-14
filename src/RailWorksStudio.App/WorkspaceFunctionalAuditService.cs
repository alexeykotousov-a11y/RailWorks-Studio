using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

/// <summary>
/// RC29.0 Workspace Functional Audit.
/// Keeps an explicit, code-level matrix of major workspace modules and their current commercial readiness.
/// The service is intentionally UI-safe: it does not execute long scans or mutate user data.
/// </summary>
public sealed class WorkspaceFunctionalAuditService
{
    private readonly CommercialWorkspaceFrameworkService _framework;

    public WorkspaceFunctionalAuditService(CommercialWorkspaceFrameworkService framework)
    {
        _framework = framework ?? throw new ArgumentNullException(nameof(framework));
    }

    public WorkspaceFunctionalAuditSnapshot BuildSnapshot()
    {
        var workspaces = _framework.GetWorkspaces();
        var items = new List<WorkspaceFunctionalAuditItem>();

        foreach (var workspace in workspaces)
        {
            foreach (var module in workspace.Modules)
            {
                var readiness = ClassifyReadiness(module.State);
                items.Add(new WorkspaceFunctionalAuditItem(
                    workspace.Id,
                    workspace.Title,
                    module.Title,
                    module.State,
                    readiness,
                    BuildNextAction(workspace.Id, module.Title, readiness)));
            }
        }

        var total = items.Count;
        var live = items.Count(i => i.Readiness == WorkspaceFunctionalReadiness.Live);
        var partial = items.Count(i => i.Readiness == WorkspaceFunctionalReadiness.Partial);
        var planned = items.Count(i => i.Readiness == WorkspaceFunctionalReadiness.Planned);
        var frameworkOnly = items.Count(i => i.Readiness == WorkspaceFunctionalReadiness.FrameworkOnly);

        var score = total == 0 ? 0 : (int)Math.Round(((live * 1.0) + (partial * 0.55) + (frameworkOnly * 0.25)) / total * 100);

        return new WorkspaceFunctionalAuditSnapshot(
            DateTimeOffset.Now,
            total,
            live,
            partial,
            planned,
            frameworkOnly,
            score,
            items);
    }

    private static WorkspaceFunctionalReadiness ClassifyReadiness(string state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return WorkspaceFunctionalReadiness.FrameworkOnly;
        }

        if (state.Contains("Подключено", StringComparison.OrdinalIgnoreCase) ||
            state.Contains("Активно", StringComparison.OrdinalIgnoreCase) ||
            state.Contains("Существующий модуль", StringComparison.OrdinalIgnoreCase) ||
            state.Contains("Совместимо", StringComparison.OrdinalIgnoreCase))
        {
            return WorkspaceFunctionalReadiness.Live;
        }

        if (state.Contains("частично", StringComparison.OrdinalIgnoreCase) ||
            state.Contains("подключается", StringComparison.OrdinalIgnoreCase))
        {
            return WorkspaceFunctionalReadiness.Partial;
        }

        if (state.Contains("План", StringComparison.OrdinalIgnoreCase))
        {
            return WorkspaceFunctionalReadiness.Planned;
        }

        if (state.Contains("каркас", StringComparison.OrdinalIgnoreCase) || state.StartsWith("RC28", StringComparison.OrdinalIgnoreCase))
        {
            return WorkspaceFunctionalReadiness.FrameworkOnly;
        }

        return WorkspaceFunctionalReadiness.FrameworkOnly;
    }

    private static string BuildNextAction(string workspaceId, string moduleTitle, WorkspaceFunctionalReadiness readiness)
    {
        return readiness switch
        {
            WorkspaceFunctionalReadiness.Live => "Проверить UX-сценарий и оставить подключенным к существующей логике.",
            WorkspaceFunctionalReadiness.Partial => "Связать карточку рабочего пространства с реальным сервисом и результатами последнего сканирования.",
            WorkspaceFunctionalReadiness.Planned => $"Запланировать реализацию в ближайших RC29.x этапах для модуля {workspaceId}/{moduleTitle}.",
            _ => "Сохранить как навигационный каркас и наполнить данными после подключения сервисов."
        };
    }
}

public sealed record WorkspaceFunctionalAuditSnapshot(
    DateTimeOffset CreatedAt,
    int TotalModules,
    int LiveModules,
    int PartialModules,
    int PlannedModules,
    int FrameworkOnlyModules,
    int FunctionalReadinessScore,
    IReadOnlyList<WorkspaceFunctionalAuditItem> Items)
{
    public string Summary =>
        $"RC29.0 audit: {FunctionalReadinessScore}% functional readiness across {TotalModules} workspace modules. " +
        $"Live={LiveModules}, Partial={PartialModules}, Planned={PlannedModules}, FrameworkOnly={FrameworkOnlyModules}.";
}

public sealed record WorkspaceFunctionalAuditItem(
    string WorkspaceId,
    string WorkspaceTitle,
    string ModuleTitle,
    string CurrentState,
    WorkspaceFunctionalReadiness Readiness,
    string NextAction);

public enum WorkspaceFunctionalReadiness
{
    Live,
    Partial,
    Planned,
    FrameworkOnly
}
