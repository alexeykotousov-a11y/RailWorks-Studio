using System.Windows.Input;

namespace RailWorksStudio.App;

public static class RibbonCommands
{
    public static readonly RoutedUICommand OpenRoutes = Create("Open routes workspace", nameof(OpenRoutes));
    public static readonly RoutedUICommand OpenRouteAnalysis = Create("Open route analysis workspace", nameof(OpenRouteAnalysis));
    public static readonly RoutedUICommand OpenScenarioAnalysis = Create("Open scenario analysis workspace", nameof(OpenScenarioAnalysis));
    public static readonly RoutedUICommand StartScan = Create("Start route scan", nameof(StartScan));
    public static readonly RoutedUICommand OpenAiRecovery = Create("Open AI recovery workspace", nameof(OpenAiRecovery));
    public static readonly RoutedUICommand OpenLibrary = Create("Open library workspace", nameof(OpenLibrary));
    public static readonly RoutedUICommand OpenReports = Create("Open reports workspace", nameof(OpenReports));
    public static readonly RoutedUICommand OpenTools = Create("Open tools workspace", nameof(OpenTools));
    public static readonly RoutedUICommand OpenDatabase = Create("Open database workspace", nameof(OpenDatabase));
    public static readonly RoutedUICommand OpenHelp = Create("Open help workspace", nameof(OpenHelp));
    public static readonly RoutedUICommand CancelOperation = Create("Cancel current operation", nameof(CancelOperation));
    public static readonly RoutedUICommand QuickScan = Create("Run quick scan", nameof(QuickScan));
    public static readonly RoutedUICommand QuickExport = Create("Run quick export", nameof(QuickExport));
    public static readonly RoutedUICommand QuickRefresh = Create("Refresh current workspace", nameof(QuickRefresh));
    public static readonly RoutedUICommand OpenSettings = Create("Open settings workspace", nameof(OpenSettings));

    public static readonly RoutedUICommand NewProject = Create("Create new project", nameof(NewProject));
    public static readonly RoutedUICommand OpenProject = Create("Open project", nameof(OpenProject));
    public static readonly RoutedUICommand SaveProject = Create("Save project", nameof(SaveProject));
    public static readonly RoutedUICommand SaveProjectAs = Create("Save project as", nameof(SaveProjectAs));
    public static readonly RoutedUICommand CloseProject = Create("Close project", nameof(CloseProject));
    public static readonly RoutedUICommand ImportProject = Create("Import project", nameof(ImportProject));
    public static readonly RoutedUICommand ExportProject = Create("Export project", nameof(ExportProject));

    private static RoutedUICommand Create(string text, string name)
    {
        return new RoutedUICommand(text, name, typeof(RibbonCommands));
    }
}
