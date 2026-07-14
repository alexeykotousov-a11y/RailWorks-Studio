using System;
using System.Collections.Generic;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class WorkspaceManagerNavigationService
{
    private readonly CommercialWorkspaceFrameworkService _framework;
    private readonly List<WorkspaceNavigationEntry> _history = new();
    private int _currentIndex = -1;

    public WorkspaceManagerNavigationService(CommercialWorkspaceFrameworkService framework)
    {
        _framework = framework ?? throw new ArgumentNullException(nameof(framework));
    }

    public WorkspaceNavigationSnapshot NavigateTo(string workspaceId)
    {
        var workspace = _framework.GetWorkspace(workspaceId) ?? _framework.GetWorkspace("routes");
        if (workspace == null)
        {
            return WorkspaceNavigationSnapshot.Empty;
        }

        if (_currentIndex >= 0 && _currentIndex < _history.Count &&
            _history[_currentIndex].WorkspaceId.Equals(workspace.Id, StringComparison.OrdinalIgnoreCase))
        {
            return CreateSnapshot(workspace, "Текущая рабочая область уже активна.");
        }

        if (_currentIndex < _history.Count - 1)
        {
            _history.RemoveRange(_currentIndex + 1, _history.Count - _currentIndex - 1);
        }

        _history.Add(new WorkspaceNavigationEntry(workspace.Id, workspace.Title, DateTime.Now));
        _currentIndex = _history.Count - 1;
        return CreateSnapshot(workspace, "Навигация выполнена через Workspace Manager.");
    }

    public WorkspaceNavigationSnapshot NavigateBack()
    {
        if (!CanGoBack)
        {
            return CreateSnapshot(CurrentWorkspace, "Назад: предыдущей рабочей области нет.");
        }

        _currentIndex--;
        return CreateSnapshot(CurrentWorkspace, "Выполнен переход назад по истории рабочих областей.");
    }

    public WorkspaceNavigationSnapshot NavigateForward()
    {
        if (!CanGoForward)
        {
            return CreateSnapshot(CurrentWorkspace, "Вперед: следующей рабочей области нет.");
        }

        _currentIndex++;
        return CreateSnapshot(CurrentWorkspace, "Выполнен переход вперед по истории рабочих областей.");
    }

    public CommercialWorkspaceDefinition? CurrentWorkspace
    {
        get
        {
            if (_currentIndex < 0 || _currentIndex >= _history.Count)
            {
                return null;
            }

            return _framework.GetWorkspace(_history[_currentIndex].WorkspaceId);
        }
    }

    public bool CanGoBack => _currentIndex > 0;
    public bool CanGoForward => _currentIndex >= 0 && _currentIndex < _history.Count - 1;

    public IReadOnlyList<WorkspaceNavigationEntry> GetHistory() => _history.ToArray();

    private WorkspaceNavigationSnapshot CreateSnapshot(CommercialWorkspaceDefinition? workspace, string managerMessage)
    {
        if (workspace == null)
        {
            return WorkspaceNavigationSnapshot.Empty;
        }

        var recent = _history
            .Skip(Math.Max(0, _history.Count - 5))
            .Select(h => h.Title)
            .ToArray();

        return new WorkspaceNavigationSnapshot(
            workspace,
            CanGoBack,
            CanGoForward,
            _currentIndex + 1,
            _history.Count,
            managerMessage,
            recent);
    }
}

public sealed record WorkspaceNavigationEntry(string WorkspaceId, string Title, DateTime ActivatedAt);

public sealed record WorkspaceNavigationSnapshot(
    CommercialWorkspaceDefinition? Workspace,
    bool CanGoBack,
    bool CanGoForward,
    int Position,
    int Count,
    string ManagerMessage,
    IReadOnlyList<string> RecentWorkspaces)
{
    public static WorkspaceNavigationSnapshot Empty { get; } = new(null, false, false, 0, 0, "Workspace Manager ожидает первую навигацию.", Array.Empty<string>());
}
