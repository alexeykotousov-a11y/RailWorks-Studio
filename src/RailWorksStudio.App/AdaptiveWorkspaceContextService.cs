namespace RailWorksStudio.App;

internal enum AdaptiveRibbonTab
{
    Home,
    Routes,
    Recovery,
    Library,
    Tools,
    File,
    Help
}

internal sealed record AdaptiveWorkspaceContextSnapshot(
    string ContextTitle,
    string Description,
    AdaptiveRibbonTab PreferredTab,
    bool ShowRoutesTab,
    bool ShowRecoveryTab,
    bool ShowLibraryTab,
    bool ShowToolsTab,
    bool ShowRouteActions,
    bool ShowRecoveryActions);

internal sealed class AdaptiveWorkspaceContextService
{
    public AdaptiveWorkspaceContextSnapshot CreateSnapshot(string? workspaceId, bool hasRoute, bool isBusy)
    {
        var id = (workspaceId ?? "routes").Trim().ToLowerInvariant();
        var preferred = id switch
        {
            "route-analysis" or "scenario-analysis" or "routes" => AdaptiveRibbonTab.Routes,
            "ai-center" or "recovery" => hasRoute ? AdaptiveRibbonTab.Recovery : AdaptiveRibbonTab.Home,
            "library" or "database" => AdaptiveRibbonTab.Library,
            "tools" or "reports" => AdaptiveRibbonTab.Tools,
            "help" => AdaptiveRibbonTab.Help,
            _ => AdaptiveRibbonTab.Home
        };

        var title = id switch
        {
            "route-analysis" => "Анализ маршрута",
            "scenario-analysis" => "Сценарии",
            "ai-center" => "AI-восстановление",
            "library" => "Библиотека",
            "database" => "База данных",
            "reports" => "Отчёты",
            "tools" => "Инструменты",
            "help" => "Справка",
            _ => hasRoute ? "Выбранный маршрут" : "Главная"
        };

        var state = isBusy ? "выполняется операция" : hasRoute ? "маршрут выбран" : "маршрут не выбран";
        return new AdaptiveWorkspaceContextSnapshot(
            title,
            $"RC36.1: активный контекст — {title}; {state}. Ribbon адаптирован без удаления существующих команд.",
            preferred,
            ShowRoutesTab: true,
            ShowRecoveryTab: hasRoute || id is "ai-center" or "recovery",
            ShowLibraryTab: true,
            ShowToolsTab: true,
            ShowRouteActions: hasRoute,
            ShowRecoveryActions: hasRoute && !isBusy);
    }
}
