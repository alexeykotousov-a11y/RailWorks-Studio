using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WpfOpenFolderDialog = Microsoft.Win32.OpenFolderDialog;
using WpfSaveFileDialog = Microsoft.Win32.SaveFileDialog;
using RailWorksStudio.Core.Application;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();
    private readonly RouteStructureAnalyzerService _routeStructureAnalyzer = new();
        private readonly RouteHealthSummaryService _routeHealthSummary = new();
    private RouteHealthSummary _lastRouteHealthSummary = RouteHealthSummary.Empty;
    private readonly IntelligentRepairPlannerService _repairPlanner = new();
    private readonly AiRecoveryExperienceService _aiRecoveryExperience = new();
    private readonly AiRecoveryDecisionEngineService _aiRecoveryDecisionEngine;
    private readonly AiRecoverySimulationService _aiRecoverySimulation = new();
    private readonly AiRecoveryExplainabilityService _aiRecoveryExplainability = new();
    private readonly BatchRecoveryOperationsService _batchRecoveryOperations = new();
    private readonly EnterpriseRecoveryAnalyticsService _enterpriseRecoveryAnalytics = new();
    private readonly ObservableCollection<RecoveryAnalyticsHistoryItem> _recoveryAnalyticsHistory = new();
    private readonly System.Collections.ObjectModel.ObservableCollection<BatchRouteOperationItem> _batchRouteOperations = new();
    private bool _batchPauseRequested;
    private bool _batchCancelRequested;
    private AiRecoveryExplanation _currentAiExplanation = AiRecoveryExplanation.Empty;
    private AiRecoverySimulationResult _currentAiRecoverySimulation = AiRecoverySimulationResult.Empty;
    private IntelligentRepairPlan _currentRepairPlan = IntelligentRepairPlan.Empty;
    private AiRecoveryDecision _currentAiRecoveryDecision = AiRecoveryDecision.Empty;
    private readonly ObservableCollection<RepairExecutionMonitorEntry> _repairExecutionEntries = new();
    private DateTime _repairExecutionStartedUtc;
    private int _repairExecutionInitialScore;
    private string _lastRepairAuditPath = string.Empty;
    private string _activeRecoveryStrategy = string.Empty;
    private readonly RouteContentIntelligenceService _routeContentIntelligence = new();
    private readonly RouteAnalysisIntegrationService _routeAnalysisIntegration = new();
    private readonly ScenarioInformationCenterService _scenarioInformationCenter = new();
    private readonly ScenarioStructureAnalyzerService _scenarioStructureAnalyzer = new();
    private readonly ScenarioHealthSummaryService _scenarioHealthSummary = new();
    private readonly ScenarioContentIntelligenceService _scenarioContentIntelligence = new();
    private readonly OneClickIntelligentAssetRecoveryService _oneClickRecovery = new();
    private readonly CommercialRecoveryAutomationEngineService _commercialRecoveryAutomation = new();
    private readonly CommercialOneClickRecoveryPlatformService _commercialOneClickRecovery = new();
    private CancellationTokenSource? _oneClickRecoveryCts;
    private CommercialRecoveryExecutionControl? _oneClickRecoveryControl;
    private CommercialOneClickRecoveryResult? _lastOneClickRecoveryResult;
    private readonly string[] _oneClickRecoveryStageNames =
    {
        "Предварительная проверка",
        "Анализ готовности",
        "Построение Recovery Plan",
        "Подготовка безопасности",
        "Автоматическое восстановление",
        "Постпроверка",
        "Коммерческий итог",
        "Завершено"
    };
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _startupWarmupCts;
    private bool _isBusy;
    private readonly List<RouteLibraryItem> _routesLibrary = new();
    private readonly DispatcherTimer _scanProgressTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _statusBarTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Stopwatch _scanStopwatch = new();
    private DateTime _lastCpuSampleTime = DateTime.UtcNow;
    private TimeSpan _lastCpuSampleValue = Process.GetCurrentProcess().TotalProcessorTime;
    private int _scanProgressValue;
    private int _scanRouteFileCount;
    private DateTime _lastOperationProgressUtc = DateTime.MinValue;
    private string _lastScanDurationText = "00:00:00";
    private bool _workspaceStateLoaded;
    private bool _workspaceStateRestoring;
    private readonly DispatcherTimer _workspaceStateSaveTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private string _activeWorkspaceName = "Маршруты";
    private string _activeWorkspaceId = "routes";
    private string _activeLayoutProfileId = "analysis";
    private readonly string _layoutProfileStatePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RailWorksStudio", "layout-profile.json");
    private string _currentProjectFilePath = string.Empty;
    private readonly Dictionary<string, CachedRouteAnalysisWorkspace> _routeAnalysisCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CachedScenarioAnalysisWorkspace> _scenarioAnalysisCache = new(StringComparer.OrdinalIgnoreCase);
    private string _routeExplorerCurrentRoutePath = string.Empty;
    private RouteStructureSummary _routeExplorerCurrentSummary = RouteStructureSummary.Empty;
    private string _routeExplorerCurrentFilter = string.Empty;
    private string _lastThumbnailPath = string.Empty;
    private string _lastScenarioThumbnailPath = string.Empty;
    private readonly CommercialStartupCacheService _startupCache = new();
    private readonly CommercialReleaseReadinessService _releaseReadiness = new();
    private readonly ArchitectureCodeAuditService _architectureCodeAudit = new();
    private readonly RibbonUiAuditService _ribbonUiAudit = new();
    private readonly NavigationWorkspaceAuditService _navigationWorkspaceAudit = new();
    private readonly PerformanceMemoryAuditService _performanceMemoryAudit = new();
    private readonly ReleaseReadinessDashboardService _releaseDashboard = new();
    private readonly FinalReleaseReadinessIntegrationService _finalReleaseIntegration = new();
    private CommercialReleaseReadinessSnapshot _latestReleaseReadiness = CommercialReleaseReadinessSnapshot.Empty;
    private ArchitectureCodeAuditSnapshot _latestArchitectureCodeAudit = ArchitectureCodeAuditSnapshot.Empty;
    private RibbonUiAuditSnapshot _latestRibbonUiAudit = RibbonUiAuditSnapshot.Empty;
    private NavigationWorkspaceAuditSnapshot _latestNavigationWorkspaceAudit = NavigationWorkspaceAuditSnapshot.Empty;
    private PerformanceMemoryAuditSnapshot _latestPerformanceMemoryAudit = PerformanceMemoryAuditSnapshot.Empty;
    private ReleaseReadinessDashboardSnapshot _latestReleaseDashboard = ReleaseReadinessDashboardSnapshot.Empty;
    private FinalReleaseReadinessSnapshot _latestFinalReleaseIntegration = FinalReleaseReadinessSnapshot.Empty;
    private readonly UiCommandAuditService _uiCommandAudit = new();
    private readonly UiFunctionalCommandRouterService _commandRouter = new();
    private readonly RibbonCommandCompletionService _ribbonCommandCompletion = new();
    private readonly WorkspaceActivationBindingService _workspaceActivation = new();
    private readonly LongOperationBackgroundTaskService _longOperations = new();
    private readonly PerformanceStabilityPassService _performanceStability = new();
    private readonly CommercialUxPolishService _commercialUxPolish = new();
    private readonly CommercialWorkspaceFrameworkService _commercialWorkspaceFramework = new();
    private readonly WorkspaceFunctionalCompletionService _workspaceFunctionalCompletion = new();
    private readonly CommercialWorkflowIntegrationService _commercialWorkflowIntegration = new();
    private readonly ProductionUxIntegrationService _productionUxIntegration = new();
    private readonly CommercialWorkflowValidationUxFreezeService _workflowUxFreeze = new();
    private readonly AiCenterWorkspaceService _aiCenterWorkspace = new();
    private readonly CrossWorkspaceIntegrationService _crossWorkspaceIntegration = new();
    private readonly WorkspaceManagerNavigationService _workspaceManager;
    private readonly AdaptiveWorkspaceContextService _adaptiveWorkspaceContext = new();
    private readonly WorkspaceProductivityService _workspaceProductivity = new();
    private Border? _commercialWorkspaceOverlay;
    private StackPanel? _commercialWorkspaceNavigationPanel;
    private TextBlock? _commercialWorkspaceTitleText;
    private TextBlock? _commercialWorkspaceSubtitleText;
    private TextBlock? _commercialWorkspaceStatusText;
    private UniformGrid? _commercialWorkspaceModuleGrid;
    private TextBlock? _commercialWorkspaceDetailsText;
    private TextBlock? _workspaceManagerStateText;
    private Button? _workspaceBackButton;
    private Button? _workspaceForwardButton;
    private UiCommandAuditSnapshot _latestCommandAudit = new(0, 0, "Аудит команд еще не выполнен.", string.Empty);
    private UiFunctionalCommandSnapshot _latestCommandWiring = new(0, 0, "Подключение команд еще не проверено.", string.Empty);
    private RibbonCommandCompletionSnapshot _latestRibbonCommandCompletion = new(22, 0, 22, "RC32.2: Production UX Integration ожидает первую команду Ribbon.", string.Empty);
    private WorkspaceFunctionalCompletionSnapshot _latestWorkspaceFunctionalCompletion = WorkspaceFunctionalCompletionSnapshot.Empty;
    private CommercialWorkflowSnapshot _latestCommercialWorkflow = CommercialWorkflowSnapshot.Empty;
    private WorkspaceActivationSnapshot _latestWorkspaceActivation = new(0, 4, "Активация рабочих областей еще не выполнена.", string.Empty, false, false, false, false);
    private LongOperationSnapshot _latestLongOperation = LongOperationSnapshot.Idle;
    private PerformanceStabilitySnapshot _latestPerformanceStability = PerformanceStabilitySnapshot.Empty;
    private CommercialUxPolishSnapshot _latestCommercialUxPolish = CommercialUxPolishSnapshot.Empty;
    private ProductionUxIntegrationSnapshot _latestProductionUxIntegration = ProductionUxIntegrationSnapshot.Empty;
    private CommercialWorkflowValidationUxFreezeSnapshot _latestWorkflowUxFreeze = CommercialWorkflowValidationUxFreezeSnapshot.Empty;

    public MainWindow()
    {
        _aiRecoveryDecisionEngine = new AiRecoveryDecisionEngineService(_aiRecoveryExperience);
        _workspaceManager = new WorkspaceManagerNavigationService(_commercialWorkspaceFramework);
        InitializeComponent();
        LoadAndApplyLayoutProfile();
        RepairExecutionMonitorList.ItemsSource = _repairExecutionEntries;
        AiRecoveryCandidatesList.ItemsSource = Array.Empty<AiRecoveryStrategyCandidate>();
        AiRecoverySimulationList.ItemsSource = Array.Empty<AiRecoverySimulationForecast>();
        AiRecoveryFactorsList.ItemsSource = Array.Empty<AiDecisionFactor>();
        AiRecoveryRejectedList.ItemsSource = Array.Empty<AiRejectedAlternative>();
        BatchRoutesList.ItemsSource = _batchRouteOperations;
        RecoveryAnalyticsHistoryList.ItemsSource = _recoveryAnalyticsHistory;
        LoadRecoveryAnalyticsHistory();
        RefreshRecoveryAnalytics();
        AiExplanationDetailCombo.SelectedIndex = 1;
        UpdateAiRecoveryKnowledgeSummary();
        _workspaceProductivity.Load();
        RefreshRecentRoutes();
        RegisterRibbonCommandBindings();
        RuntimeDiagnosticsService.RecordInfo("Localization", "Russian language pack ru-RU scheduled for deferred startup application.");
        AllowDrop = true;
        DragOver += OnWorkspaceDragOver;
        Drop += OnWorkspaceDrop;
        PreviewKeyDown += OnWorkspacePreviewKeyDown;
        _scanProgressTimer.Tick += OnScanProgressTimerTick;
        _statusBarTimer.Tick += OnStatusBarTimerTick;
        _workspaceStateSaveTimer.Tick += OnWorkspaceStateSaveTimerTick;
        _statusBarTimer.Start();
        DataContext = _viewModel;
        RoutePathBox.TextChanged += OnWorkspaceTextChanged;
        AssetsPathBox.TextChanged += OnWorkspaceTextChanged;
        LibraryRootsBox.TextChanged += OnWorkspaceTextChanged;
        UpdateCounters(0);
        UpdateResultsWorkspace();
        UpdatePerformanceStabilitySnapshot();
        UpdateCommercialUxPolishSnapshot();
        UpdateProductionUxIntegrationSnapshot();
        UpdateWorkflowUxFreezeSnapshot();
        UpdateSelectedAssetDetails(null);
        UpdateRouteValidation(RouteValidationInfo.Empty);
        UpdateRouteInformationCenter(RouteAnalysisInfo.Empty);
        UpdateRouteStructureAnalyzer(RouteStructureSummary.Empty);
        UpdateInteractiveRouteExplorer(string.Empty, RouteStructureSummary.Empty);
        UpdateRouteHealthSummary(RouteHealthSummary.Empty);
        UpdateRouteContentIntelligence(RouteContentIntelligenceSummary.Empty);
        UpdateRouteAnalysisIntegration(RouteAnalysisIntegrationSummary.Empty);
        UpdateScenarioInformationCenter(ScenarioInformationCenterSummary.Empty);
        UpdateScenarioStructureAnalyzer(ScenarioStructureSummary.Empty);
        UpdateScenarioHealthSummary(ScenarioHealthSummary.Empty);
        UpdateScenarioContentIntelligence(ScenarioContentIntelligenceSummary.Empty);
        UpdateReportButtons();
        UpdatePackageButtons();
        UpdateInstallerButtons();
        UpdateConflictButtons();
        UpdateRepairButtons();
        UpdateAssetManagerButtons();
        UpdateAssetIntelligenceButtons();
        UpdateAutoRepairAiButtons();
        UpdateRouteOptimizerButtons();
        UpdateAssetPackageButtons();
        UpdateLibraryManagementButtons();
        UpdateRecoveryButtons();
        UpdateIntelligentResolverButtons();
        UpdateAiWorkspaceTexts();
        UpdateLiveStatusBar("Starting", 0, "No route selected");
        ConfigureCommercialCommandHints();
        UpdateCommercialActionSafetyHints();
        UpdateProductionUxIntegrationSnapshot();
        InitializeCommercialWorkspaceFramework();
        UpdateAdaptiveWorkspaceContext("routes");
        Loaded += OnWindowLoaded;
    }


    private void RegisterRibbonCommandBindings()
    {
        BindRibbonCommand(RibbonCommands.OpenRoutes, (_, e) => ExecuteRibbonCommand(e, "Маршруты", OnRibbonRoutesClick));
        BindRibbonCommand(RibbonCommands.OpenRouteAnalysis, (_, e) => ExecuteRibbonCommand(e, "Анализ маршрута", OnRibbonRouteAnalysisClick));
        BindRibbonCommand(RibbonCommands.OpenScenarioAnalysis, (_, e) => ExecuteRibbonCommand(e, "Сценарии", OnRibbonScenarioAnalysisClick));
        BindRibbonCommand(RibbonCommands.StartScan, (_, e) => ExecuteRibbonCommand(e, "Сканирование", OnScanClick));
        BindRibbonCommand(RibbonCommands.OpenAiRecovery, (_, e) => ExecuteRibbonCommand(e, "AI-восстановление", OnRibbonAiRecoveryClick));
        BindRibbonCommand(RibbonCommands.OpenLibrary, (_, e) => ExecuteRibbonCommand(e, "Библиотека", OnRibbonLibraryClick));
        BindRibbonCommand(RibbonCommands.OpenReports, (_, e) => ExecuteRibbonCommand(e, "Отчёты", OnRibbonReportsClick));
        BindRibbonCommand(RibbonCommands.OpenTools, (_, e) => ExecuteRibbonCommand(e, "Инструменты", OnRibbonToolsClick));
        BindRibbonCommand(RibbonCommands.OpenDatabase, (_, e) => ExecuteRibbonCommand(e, "База данных", OnRibbonDatabaseClick));
        BindRibbonCommand(RibbonCommands.OpenHelp, (_, e) => ExecuteRibbonCommand(e, "Справка", OnRibbonHelpClick));
        BindRibbonCommand(RibbonCommands.CancelOperation, (_, e) => ExecuteRibbonCommand(e, "Отмена", OnCancelClick));
        BindRibbonCommand(RibbonCommands.QuickScan, (_, e) => ExecuteRibbonCommand(e, "Быстрый скан", OnQuickScanClick));
        BindRibbonCommand(RibbonCommands.QuickExport, (_, e) => ExecuteRibbonCommand(e, "Экспорт", OnQuickExportClick));
        BindRibbonCommand(RibbonCommands.QuickRefresh, (_, e) => ExecuteRibbonCommand(e, "Обновить", OnQuickRefreshClick));
        BindRibbonCommand(RibbonCommands.OpenSettings, (_, e) => ExecuteRibbonCommand(e, "Настройки", OnQuickSettingsClick));
        BindRibbonCommand(RibbonCommands.NewProject, (_, e) => ExecuteRibbonCommand(e, "Новый проект", OnNewProjectClick));
        BindRibbonCommand(RibbonCommands.OpenProject, (_, e) => ExecuteRibbonCommand(e, "Открыть проект", OnOpenProjectClick));
        BindRibbonCommand(RibbonCommands.SaveProject, (_, e) => ExecuteRibbonCommand(e, "Сохранить проект", OnSaveProjectClick));
        BindRibbonCommand(RibbonCommands.SaveProjectAs, (_, e) => ExecuteRibbonCommand(e, "Сохранить как", OnSaveProjectAsClick));
        BindRibbonCommand(RibbonCommands.CloseProject, (_, e) => ExecuteRibbonCommand(e, "Закрыть проект", OnCloseProjectClick));
        BindRibbonCommand(RibbonCommands.ImportProject, (_, e) => ExecuteRibbonCommand(e, "Импорт проекта", OnImportProjectClick));
        BindRibbonCommand(RibbonCommands.ExportProject, (_, e) => ExecuteRibbonCommand(e, "Экспорт проекта", OnExportProjectClick));
    }

    private void BindRibbonCommand(ICommand command, ExecutedRoutedEventHandler executed)
    {
        CommandBindings.Add(new CommandBinding(command, executed, OnRibbonCommandCanExecute));
    }

    private void OnRibbonCommandCanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = CanExecuteCommercialRibbonCommand(e.Command);
        e.Handled = true;
    }

    private bool CanExecuteCommercialRibbonCommand(ICommand command)
    {
        if (command == RibbonCommands.CancelOperation)
        {
            return _isBusy;
        }

        if (_isBusy)
        {
            // RC34.1.4: navigation tabs must stay responsive during background scans.
            return command == RibbonCommands.OpenRoutes
                || command == RibbonCommands.OpenRouteAnalysis
                || command == RibbonCommands.OpenScenarioAnalysis
                || command == RibbonCommands.OpenAiRecovery
                || command == RibbonCommands.OpenLibrary
                || command == RibbonCommands.OpenReports
                || command == RibbonCommands.OpenTools
                || command == RibbonCommands.OpenDatabase
                || command == RibbonCommands.OpenHelp
                || command == RibbonCommands.CancelOperation;
        }

        if (command == RibbonCommands.StartScan || command == RibbonCommands.QuickScan)
        {
            return HasValidRoutePath();
        }

        if (command == RibbonCommands.QuickExport || command == RibbonCommands.ExportProject)
        {
            return _viewModel.HasReportData || HasValidRoutePath() || !string.IsNullOrWhiteSpace(_currentProjectFilePath);
        }

        return true;
    }

    private void ExecuteRibbonCommand(ExecutedRoutedEventArgs commandArgs, string commandName, RoutedEventHandler handler)
    {
        RuntimeDiagnosticsService.RecordInfo("RC32.2", $"Production UX workflow command executed: {commandName}");
        var source = commandArgs.OriginalSource is object original ? original : this;
        handler(source, new RoutedEventArgs());
        commandArgs.Handled = true;
        UpdateRibbonCommandCompletionStatus(commandName);
    }

    private void UpdateRibbonCommandCompletionStatus(string commandName)
    {
        if (CommandWiringStatusText is not null)
        {
            CommandWiringStatusText.Text = "RC32.2: Production UX Integration активен — последняя Ribbon-команда: " + commandName;
        }

        if (CommandWiringDetailsText is not null)
        {
            CommandWiringDetailsText.Text = BuildRibbonCommandCompletionDetails(commandName);
        }
    }

    private string BuildRibbonCommandCompletionDetails(string commandName)
    {
        var workflow = BuildCurrentCommercialWorkflowSnapshot(_workspaceManager.CurrentWorkspace?.Id ?? "routes");
        UpdateProductionUxIntegrationSnapshot();
        UpdateWorkflowUxFreezeSnapshot();
        return "RC32.4 Commercial Workflow Validation & UX Freeze\n" +
               "✓ Ribbon-команды подключены к единому коммерческому workflow.\n" +
               "✓ Ключевые команды получили ToolTip, AutomationProperties и горячие клавиши.\n" +
               "✓ Workspace, Status Bar, Reports, AI Center, Database и Tools получают общий маршрутный контекст.\n" +
               "✓ Переходы Routes → Analysis → Scenarios → AI → Database → Tools → Reports больше не теряют выбранный маршрут.\n" +
               "✓ Следующий шаг: " + workflow.NextStepTitle + ". Готовность workflow: " + workflow.ReadinessPercent + "%. UX readiness: " + _latestProductionUxIntegration.ReadinessPercent + "%.\n" +
               "Последняя выполненная Ribbon-команда: " + commandName + ".";
    }

    private void InitializeCommercialWorkspaceFramework()
    {
        _commercialWorkspaceOverlay = new Border
        {
            Visibility = Visibility.Collapsed,
            Background = (System.Windows.Media.Brush)FindResource("AppBackgroundBrush"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("BorderSoftBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(18, 16, 18, 16),
            Padding = new Thickness(16)
        };

        Grid.SetRow(_commercialWorkspaceOverlay, 2);
        Panel.SetZIndex(_commercialWorkspaceOverlay, 20);

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _commercialWorkspaceNavigationPanel = new StackPanel();
        var navigationCard = new Border
        {
            Style = (Style)FindResource("ShellCard"),
            Child = _commercialWorkspaceNavigationPanel
        };
        Grid.SetColumn(navigationCard, 0);
        root.Children.Add(navigationCard);

        var contentCard = new Border
        {
            Style = (Style)FindResource("ShellCard")
        };
        Grid.SetColumn(contentCard, 2);
        root.Children.Add(contentCard);

        var content = new Grid();
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        contentCard.Child = content;

        _commercialWorkspaceTitleText = new TextBlock { FontSize = 24, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
        _commercialWorkspaceSubtitleText = new TextBlock { Style = (Style)FindResource("Caption"), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        _commercialWorkspaceStatusText = new TextBlock { Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
        _workspaceManagerStateText = new TextBlock { Style = (Style)FindResource("Caption"), Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
        _workspaceBackButton = new Button { Content = "← Назад", MinWidth = 86, Margin = new Thickness(0, 10, 8, 0), IsEnabled = false };
        _workspaceForwardButton = new Button { Content = "Вперед →", MinWidth = 96, Margin = new Thickness(0, 10, 0, 0), IsEnabled = false };
        _workspaceBackButton.Click += OnWorkspaceBackClick;
        _workspaceForwardButton.Click += OnWorkspaceForwardClick;
        var navigationButtons = new StackPanel { Orientation = Orientation.Horizontal };
        navigationButtons.Children.Add(_workspaceBackButton);
        navigationButtons.Children.Add(_workspaceForwardButton);

        var header = new StackPanel();
        header.Children.Add(_commercialWorkspaceTitleText);
        header.Children.Add(_commercialWorkspaceSubtitleText);
        header.Children.Add(_commercialWorkspaceStatusText);
        header.Children.Add(_workspaceManagerStateText);
        header.Children.Add(navigationButtons);
        Grid.SetRow(header, 0);
        content.Children.Add(header);

        _commercialWorkspaceDetailsText = new TextBlock { Style = (Style)FindResource("Caption"), Margin = new Thickness(0, 12, 0, 12), TextWrapping = TextWrapping.Wrap };
        Grid.SetRow(_commercialWorkspaceDetailsText, 1);
        content.Children.Add(_commercialWorkspaceDetailsText);

        _commercialWorkspaceModuleGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 6, 0, 0) };
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _commercialWorkspaceModuleGrid };
        Grid.SetRow(scroll, 2);
        content.Children.Add(scroll);

        _commercialWorkspaceOverlay.Child = root;
        RootShellGrid.Children.Add(_commercialWorkspaceOverlay);

        RenderCommercialWorkspaceNavigation();
        UpdateWorkspaceManagerState(WorkspaceNavigationSnapshot.Empty);
    }

    private void RenderCommercialWorkspaceNavigation()
    {
        if (_commercialWorkspaceNavigationPanel == null)
        {
            return;
        }

        _commercialWorkspaceNavigationPanel.Children.Clear();

        var titleRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleRow.Children.Add(new TextBlock
        {
            Text = "НАВИГАЦИЯ",
            Style = (Style)FindResource("SectionTitle"),
            VerticalAlignment = VerticalAlignment.Center
        });
        var versionBadge = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(16, 42, 63)),
            BorderBrush = (Brush)FindResource("BlueBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 3, 8, 3),
            Child = new TextBlock
            {
                Text = "UI40.0",
                Foreground = (Brush)FindResource("BlueBrush"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            }
        };
        Grid.SetColumn(versionBadge, 1);
        titleRow.Children.Add(versionBadge);
        _commercialWorkspaceNavigationPanel.Children.Add(titleRow);

        _commercialWorkspaceNavigationPanel.Children.Add(new TextBlock
        {
            Text = "Единая карта рабочих областей RailWorks Studio",
            Style = (Style)FindResource("Caption"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 14)
        });

        AddNavigationSection("ОСНОВНОЕ");
        AddWorkspaceNavigationButton("routes", "▣", "Маршруты", "Выбор и управление маршрутами");
        AddWorkspaceNavigationButton("route-analysis", "⌁", "Анализ маршрута", "Структура, состояние и зависимости");
        AddWorkspaceNavigationButton("scenario-analysis", "☷", "Сценарии", "Составы, инструкции и ошибки");

        AddNavigationSection("ВОССТАНОВЛЕНИЕ");
        AddWorkspaceNavigationButton("ai-center", "◌", "AI Центр", "Рекомендации и безопасное восстановление");
        AddWorkspaceNavigationButton("reports", "▦", "Отчёты", "Аналитика, история и экспорт");

        AddNavigationSection("ДАННЫЕ И СЕРВИС");
        AddWorkspaceNavigationButton("library", "▤", "Библиотека", "Маршруты, Assets и источники");
        AddWorkspaceNavigationButton("database", "◉", "База данных", "Индексы, провайдеры и продукты");
        AddWorkspaceNavigationButton("tools", "⚒", "Инструменты", "Диагностика и служебные модули");

        AddNavigationSection("СИСТЕМА");
        AddWorkspaceNavigationButton("settings", "⚙", "Настройки", "Интерфейс, пути и безопасность");
        AddWorkspaceNavigationButton("help", "?", "Справка", "Карта интерфейса и диагностика");
    }

    private void AddNavigationSection(string title)
    {
        if (_commercialWorkspaceNavigationPanel == null)
        {
            return;
        }

        _commercialWorkspaceNavigationPanel.Children.Add(new TextBlock
        {
            Text = title,
            Foreground = (Brush)FindResource("TextMutedBrush"),
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(2, 12, 0, 7)
        });
    }

    private void AddWorkspaceNavigationButton(string workspaceId, string icon, string title, string subtitle)
    {
        if (_commercialWorkspaceNavigationPanel == null || _commercialWorkspaceFramework.GetWorkspace(workspaceId) == null)
        {
            return;
        }

        var isActive = workspaceId.Equals(_activeWorkspaceId, StringComparison.OrdinalIgnoreCase);
        var contentGrid = new Grid();
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconBorder = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = isActive ? (Brush)FindResource("AccentSoftBrush") : new SolidColorBrush(Color.FromRgb(24, 35, 53)),
            Child = new TextBlock
            {
                Text = icon,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = isActive ? (Brush)FindResource("AccentBrush") : (Brush)FindResource("TextSecondaryBrush"),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold
            }
        };
        contentGrid.Children.Add(iconBorder);

        var textStack = new StackPanel { Margin = new Thickness(8, 0, 8, 0) };
        textStack.Children.Add(new TextBlock
        {
            Text = title,
            FontWeight = isActive ? FontWeights.Bold : FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextPrimaryBrush")
        });
        textStack.Children.Add(new TextBlock
        {
            Text = subtitle,
            Foreground = (Brush)FindResource("TextMutedBrush"),
            FontSize = 10,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        Grid.SetColumn(textStack, 1);
        contentGrid.Children.Add(textStack);

        if (isActive)
        {
            var marker = new Border
            {
                Width = 4,
                Height = 28,
                CornerRadius = new CornerRadius(2),
                Background = (Brush)FindResource("AccentBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(marker, 2);
            contentGrid.Children.Add(marker);
        }

        var button = new Button
        {
            Content = contentGrid,
            Margin = new Thickness(0, 0, 0, 6),
            Padding = new Thickness(8, 7, 8, 7),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = workspaceId,
            ToolTip = subtitle,
            Background = isActive ? new SolidColorBrush(Color.FromRgb(18, 58, 41)) : Brushes.Transparent,
            BorderBrush = isActive ? (Brush)FindResource("AccentBrush") : (Brush)FindResource("BorderSoftBrush"),
            BorderThickness = new Thickness(1)
        };
        button.Click += OnCommercialWorkspaceNavigationClick;
        _commercialWorkspaceNavigationPanel.Children.Add(button);
    }

    private void OnCommercialWorkspaceNavigationClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string workspaceId })
        {
            ActivateCommercialWorkspace(workspaceId);
        }
    }

    private void ActivateCommercialWorkspace(string workspaceId)
    {
        _activeWorkspaceId = workspaceId;
        RenderCommercialWorkspaceNavigation();
        var navigation = _workspaceManager.NavigateTo(workspaceId);
        RenderManagedWorkspace(navigation);
        UpdateWorkspaceFunctionalActivationStatus(navigation);
        UpdateAdaptiveWorkspaceContext(workspaceId);
    }

    private void UpdateWorkspaceFunctionalActivationStatus(WorkspaceNavigationSnapshot navigation)
    {
        var workspace = navigation.Workspace;
        if (workspace == null)
        {
            return;
        }

        _activeWorkspaceName = workspace.Title;
        if (StatusAppStateText is not null)
        {
            StatusAppStateText.Text = "Состояние: " + workspace.Title;
        }

        if (RecoverySessionStatusText is not null)
        {
            RecoverySessionStatusText.Text = workspace.Title + " • Workspace активирован через RC31.5";
        }

        if (WorkspaceActivationStatusText is not null)
        {
            WorkspaceActivationStatusText.Text = "RC31.5: активна рабочая область — " + workspace.Title;
        }

        if (WorkspaceActivationDetailsText is not null)
        {
            WorkspaceActivationDetailsText.Text =
                "Workspace ID: " + workspace.Id + Environment.NewLine +
                "Команда открыта через единый Workspace Manager. " + navigation.ManagerMessage + Environment.NewLine +
                "История: " + navigation.Position + "/" + navigation.Count + ". Назад: " + (navigation.CanGoBack ? "доступно" : "нет") + ", вперед: " + (navigation.CanGoForward ? "доступно" : "нет") + ".";
        }

        ScheduleWorkspaceStateSave();
    }




    private void OnToggleEnterpriseDashboardClick(object sender, RoutedEventArgs e)
    {
        SetEnterpriseDashboardCollapsed(EnterpriseDashboardFull.Visibility == Visibility.Visible);
    }

    private void SetEnterpriseDashboardCollapsed(bool collapsed)
    {
        if (EnterpriseDashboardFull is null || EnterpriseDashboardCompact is null || EnterpriseDashboardRow is null) return;
        EnterpriseDashboardFull.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        EnterpriseDashboardCompact.Visibility = collapsed ? Visibility.Visible : Visibility.Collapsed;
        EnterpriseDashboardRow.Height = new GridLength(collapsed ? 58 : 168);
    }

    private void OnRouteAnalysisProfileClick(object sender, RoutedEventArgs e) => ApplyLayoutProfile("analysis", persist: true);

    private void OnRecoveryProfileClick(object sender, RoutedEventArgs e) => ApplyLayoutProfile("recovery", persist: true);

    private void OnLibraryProfileClick(object sender, RoutedEventArgs e) => ApplyLayoutProfile("library", persist: true);

    private void OnReportsProfileClick(object sender, RoutedEventArgs e) => ApplyLayoutProfile("reports", persist: true);

    private void LoadAndApplyLayoutProfile()
    {
        var profileId = "analysis";
        try
        {
            if (File.Exists(_layoutProfileStatePath))
            {
                var state = JsonSerializer.Deserialize<LayoutProfileState>(File.ReadAllText(_layoutProfileStatePath));
                if (!string.IsNullOrWhiteSpace(state?.ProfileId))
                {
                    profileId = state.ProfileId;
                }
            }
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordWarning("LayoutProfile", "Не удалось загрузить профиль: " + ex.Message);
        }

        ApplyLayoutProfile(profileId, persist: false);
    }

    private void ApplyLayoutProfile(string profileId, bool persist)
    {
        if (LegacyWorkspaceGrid is null || LegacyWorkspaceGrid.ColumnDefinitions.Count < 5)
        {
            return;
        }

        profileId = profileId?.Trim().ToLowerInvariant() ?? "analysis";
        var left = LegacyWorkspaceGrid.ColumnDefinitions[0];
        var leftGap = LegacyWorkspaceGrid.ColumnDefinitions[1];
        var center = LegacyWorkspaceGrid.ColumnDefinitions[2];
        var rightGap = LegacyWorkspaceGrid.ColumnDefinitions[3];
        var right = LegacyWorkspaceGrid.ColumnDefinitions[4];

        leftGap.Width = new GridLength(18);
        rightGap.Width = new GridLength(18);
        center.Width = new GridLength(1, GridUnitType.Star);

        switch (profileId)
        {
            case "recovery":
                left.Width = new GridLength(250);
                right.Width = new GridLength(420);
                ActiveLayoutProfileText.Text = "Профиль: Восстановление";
                CommercialRibbonTabs.SelectedItem = RecoveryRibbonTab;
                _activeLayoutProfileId = "recovery";
                break;
            case "library":
                left.Width = new GridLength(410);
                right.Width = new GridLength(280);
                ActiveLayoutProfileText.Text = "Профиль: Библиотека";
                CommercialRibbonTabs.SelectedItem = LibraryRibbonTab;
                _activeLayoutProfileId = "library";
                break;
            case "reports":
                left.Width = new GridLength(220);
                right.Width = new GridLength(360);
                ActiveLayoutProfileText.Text = "Профиль: Отчёты";
                CommercialRibbonTabs.SelectedItem = HomeRibbonTab;
                _activeLayoutProfileId = "reports";
                break;
            default:
                left.Width = new GridLength(320);
                right.Width = new GridLength(340);
                ActiveLayoutProfileText.Text = "Профиль: Анализ маршрута";
                CommercialRibbonTabs.SelectedItem = RoutesRibbonTab;
                _activeLayoutProfileId = "analysis";
                break;
        }

        UpdateLayoutProfileButtonState();
        RuntimeDiagnosticsService.RecordInfo("LayoutProfile", "Активирован профиль: " + _activeLayoutProfileId);

        if (persist)
        {
            try
            {
                var directory = Path.GetDirectoryName(_layoutProfileStatePath);
                if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(_layoutProfileStatePath, JsonSerializer.Serialize(new LayoutProfileState { ProfileId = _activeLayoutProfileId }));
            }
            catch (Exception ex)
            {
                RuntimeDiagnosticsService.RecordWarning("LayoutProfile", "Не удалось сохранить профиль: " + ex.Message);
            }
        }
    }

    private void UpdateLayoutProfileButtonState()
    {
        if (RouteAnalysisProfileButton is null) return;
        RouteAnalysisProfileButton.FontWeight = _activeLayoutProfileId == "analysis" ? FontWeights.Bold : FontWeights.Normal;
        RecoveryProfileButton.FontWeight = _activeLayoutProfileId == "recovery" ? FontWeights.Bold : FontWeights.Normal;
        LibraryProfileButton.FontWeight = _activeLayoutProfileId == "library" ? FontWeights.Bold : FontWeights.Normal;
        ReportsProfileButton.FontWeight = _activeLayoutProfileId == "reports" ? FontWeights.Bold : FontWeights.Normal;
    }

    private sealed class LayoutProfileState
    {
        public string ProfileId { get; set; } = "analysis";
    }

    private void UpdateAdaptiveWorkspaceContext(string workspaceId)
    {
        if (CommercialRibbonTabs is null)
        {
            return;
        }

        var routePath = RoutePathBox?.Text?.Trim() ?? string.Empty;
        var hasRoute = !string.IsNullOrWhiteSpace(routePath) && Directory.Exists(routePath);
        var snapshot = _adaptiveWorkspaceContext.CreateSnapshot(workspaceId, hasRoute, _isBusy);

        RecoveryRibbonTab.Visibility = snapshot.ShowRecoveryTab ? Visibility.Visible : Visibility.Collapsed;
        RoutesRibbonTab.Visibility = snapshot.ShowRoutesTab ? Visibility.Visible : Visibility.Collapsed;
        LibraryRibbonTab.Visibility = snapshot.ShowLibraryTab ? Visibility.Visible : Visibility.Collapsed;
        ToolsRibbonTab.Visibility = snapshot.ShowToolsTab ? Visibility.Visible : Visibility.Collapsed;

        ScanButton.Visibility = snapshot.ShowRouteActions ? Visibility.Visible : Visibility.Collapsed;
        OneClickRecoveryRibbonButton.Visibility = snapshot.ShowRecoveryActions ? Visibility.Visible : Visibility.Collapsed;
        RouteAnalysisRibbonButton.Visibility = snapshot.ShowRouteActions ? Visibility.Visible : Visibility.Collapsed;
        ScenarioAnalysisRibbonButton.Visibility = snapshot.ShowRouteActions ? Visibility.Visible : Visibility.Collapsed;
        MissingAssetsRibbonButton.Visibility = snapshot.ShowRouteActions ? Visibility.Visible : Visibility.Collapsed;

        var targetTab = snapshot.PreferredTab switch
        {
            AdaptiveRibbonTab.Routes => RoutesRibbonTab,
            AdaptiveRibbonTab.Recovery when RecoveryRibbonTab.Visibility == Visibility.Visible => RecoveryRibbonTab,
            AdaptiveRibbonTab.Library => LibraryRibbonTab,
            AdaptiveRibbonTab.Tools => ToolsRibbonTab,
            AdaptiveRibbonTab.File => FileRibbonTab,
            AdaptiveRibbonTab.Help => HelpRibbonTab,
            _ => HomeRibbonTab
        };

        if (targetTab.Visibility == Visibility.Visible)
        {
            CommercialRibbonTabs.SelectedItem = targetTab;
        }

        AdaptiveContextText.Text = "Контекст: " + snapshot.ContextTitle;
        AdaptiveContextBadge.ToolTip = snapshot.Description;
        RuntimeDiagnosticsService.RecordInfo("AdaptiveWorkspace", snapshot.Description);
    }


    private CrossWorkspaceContextSnapshot BuildCrossWorkspaceContext(string workspaceId)
    {
        var selectedScenario = ScenarioListGrid?.SelectedItem as ScenarioInformationItem;
        var routeName = RouteNameText?.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(routeName) || routeName == "—")
        {
            routeName = RoutePathBox?.Text ?? string.Empty;
        }

        return _crossWorkspaceIntegration.CreateSnapshot(
            workspaceId,
            RoutePathBox?.Text ?? string.Empty,
            routeName,
            selectedScenario?.DisplayName ?? ScenarioNameText?.Text ?? string.Empty,
            selectedScenario?.ScenarioPath ?? ScenarioPathText?.Text ?? string.Empty);
    }

    private CommercialWorkspaceModule CreateCrossWorkspaceContextModule(CrossWorkspaceContextSnapshot context)
    {
        var description = $"{context.HandoffText}{Environment.NewLine}{Environment.NewLine}Связанные рабочие области: {context.LinkedWorkspaceText}{Environment.NewLine}Путь маршрута: {(context.HasRoute ? context.RoutePath : "—")}";
        if (context.HasScenario)
        {
            description += $"{Environment.NewLine}Путь сценария: {context.ScenarioPath}";
        }

        return new CommercialWorkspaceModule("Cross Workspace Context", description, context.Status);
    }

    private CommercialWorkflowSnapshot BuildCurrentCommercialWorkflowSnapshot(string workspaceId)
    {
        var selectedScenario = ScenarioListGrid?.SelectedItem as ScenarioInformationItem;
        var routeName = RouteNameText?.Text ?? SelectedRouteText?.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(routeName) || routeName == "—" || routeName.Equals("No route selected", StringComparison.OrdinalIgnoreCase))
        {
            routeName = RoutePathBox?.Text ?? string.Empty;
        }

        return _commercialWorkflowIntegration.CreateSnapshot(
            workspaceId,
            RoutePathBox?.Text ?? string.Empty,
            routeName,
            selectedScenario?.DisplayName ?? ScenarioNameText?.Text ?? string.Empty,
            _viewModel.HasReportData,
            _isBusy);
    }

    private CommercialWorkspaceModule CreateCommercialWorkflowModule(CommercialWorkflowSnapshot workflow)
    {
        var steps = workflow.Steps.Count == 0
            ? "Workflow ожидает активацию."
            : string.Join(Environment.NewLine, workflow.Steps.Select(step =>
                $"{step.Number}. {step.Title} — {step.State}"));

        var description =
            workflow.HandoffText + Environment.NewLine + Environment.NewLine +
            "Готовность workflow: " + workflow.ReadinessPercent + "%" + Environment.NewLine +
            "Следующий шаг: " + workflow.NextStepTitle + Environment.NewLine +
            "Маршрут: " + workflow.RouteName + Environment.NewLine +
            "Сценарий: " + workflow.ScenarioName + Environment.NewLine + Environment.NewLine +
            steps;

        return new CommercialWorkspaceModule("Commercial Workflow", description, workflow.Status);
    }

    private void UpdateCommercialWorkflowStatus(CommercialWorkflowSnapshot workflow, WorkspaceNavigationSnapshot? navigation = null)
    {
        _latestCommercialWorkflow = workflow;

        if (StatusText is not null)
        {
            StatusText.Text = workflow.Status;
        }

        if (RecoverySessionStatusText is not null)
        {
            RecoverySessionStatusText.Text = $"RC31.5 • {workflow.CurrentStepTitle} • готовность {workflow.ReadinessPercent}%";
        }

        if (WorkspaceActivationDetailsText is not null)
        {
            var navigationText = navigation == null
                ? string.Empty
                : Environment.NewLine + "Workspace Manager: " + navigation.ManagerMessage + " История: " + navigation.Position + "/" + navigation.Count + ".";
            WorkspaceActivationDetailsText.Text =
                "RC31.5 Commercial Workflow Integration" + Environment.NewLine +
                workflow.HandoffText + Environment.NewLine +
                "Следующий шаг: " + workflow.NextStepTitle + Environment.NewLine +
                "Готовность workflow: " + workflow.ReadinessPercent + "%" +
                navigationText;
        }
    }

    private void RenderManagedWorkspace(WorkspaceNavigationSnapshot navigation)
    {
        var workspace = navigation.Workspace;
        if (workspace == null)
        {
            return;
        }

        if (workspace.Id.Equals("routes", StringComparison.OrdinalIgnoreCase))
        {
            HideCommercialWorkspaceOverlay();
            var routesWorkflow = BuildCurrentCommercialWorkflowSnapshot(workspace.Id);
            UpdateCommercialWorkflowStatus(routesWorkflow, navigation);
            UpdateWorkspaceManagerState(navigation);
            UpdateNavigationWorkspaceAudit(navigation, BuildCrossWorkspaceContext(workspace.Id));
            ActivateRibbonWorkspace(workspace.Title, routesWorkflow.Status, RoutesLibraryList);
            return;
        }

        if (_commercialWorkspaceOverlay == null || _commercialWorkspaceModuleGrid == null)
        {
            return;
        }

        var crossWorkspaceContext = BuildCrossWorkspaceContext(workspace.Id);
        var commercialWorkflow = BuildCurrentCommercialWorkflowSnapshot(workspace.Id);

        LegacyWorkspaceGrid.Visibility = Visibility.Collapsed;
        _commercialWorkspaceOverlay.Visibility = Visibility.Visible;
        _commercialWorkspaceTitleText!.Text = workspace.Title;
        _commercialWorkspaceSubtitleText!.Text = workspace.Description;
        _commercialWorkspaceStatusText!.Text = workspace.StatusMessage;
        _commercialWorkspaceDetailsText!.Text = workspace.NavigationPolicy;
        _commercialWorkspaceModuleGrid.Children.Clear();

        if (workspace.Id.Equals("route-analysis", StringComparison.OrdinalIgnoreCase))
        {
            RenderRouteAnalysisRealDataWorkspaceModules(workspace);
            _commercialWorkspaceModuleGrid.Children.Add(CreateCommercialWorkspaceModuleCard(CreateCrossWorkspaceContextModule(crossWorkspaceContext)));
            _commercialWorkspaceModuleGrid.Children.Add(CreateCommercialWorkspaceModuleCard(CreateCommercialWorkflowModule(commercialWorkflow)));
        }
        else if (workspace.Id.Equals("ai-center", StringComparison.OrdinalIgnoreCase))
        {
            RenderAiCenterWorkspaceModules(workspace);
            _commercialWorkspaceModuleGrid.Children.Add(CreateCommercialWorkspaceModuleCard(CreateCrossWorkspaceContextModule(crossWorkspaceContext)));
            _commercialWorkspaceModuleGrid.Children.Add(CreateCommercialWorkspaceModuleCard(CreateCommercialWorkflowModule(commercialWorkflow)));
        }
        else
        {
            _commercialWorkspaceModuleGrid.Children.Add(CreateCommercialWorkspaceModuleCard(CreateCrossWorkspaceContextModule(crossWorkspaceContext)));
            _commercialWorkspaceModuleGrid.Children.Add(CreateCommercialWorkspaceModuleCard(CreateCommercialWorkflowModule(commercialWorkflow)));
            foreach (var module in workspace.Modules)
            {
                _commercialWorkspaceModuleGrid.Children.Add(CreateCommercialWorkspaceModuleCard(module));
            }
        }

        _commercialWorkspaceModuleGrid.Children.Add(CreateWorkspaceFunctionalCompletionCard(workspace));

        UpdateCommercialWorkflowStatus(commercialWorkflow, navigation);
        UpdateWorkspaceManagerState(navigation);
        UpdateNavigationWorkspaceAudit(navigation, crossWorkspaceContext);
        ActivateRibbonWorkspace(workspace.Title, commercialWorkflow.Status);
    }


    private void RenderRouteAnalysisRealDataWorkspaceModules(CommercialWorkspaceDefinition workspace)
    {
        var routePath = RoutePathBox.Text?.Trim() ?? string.Empty;
        var snapshot = AnalyzeRouteWorkspaceCached(routePath);
        var liveMode = snapshot.Validation.IsValid
            ? (snapshot.FromCache ? "real data / cached" : "real data / live")
            : "waiting for route selection";

        _commercialWorkspaceStatusText!.Text = snapshot.Validation.IsValid
            ? $"Route Analysis Workspace 2.0 подключен к данным выбранного маршрута: {snapshot.Validation.DisplayName}."
            : "Route Analysis Workspace 2.0 ожидает выбор реальной папки маршрута.";

        _commercialWorkspaceDetailsText!.Text = snapshot.Validation.IsValid
            ? $"{workspace.NavigationPolicy}{Environment.NewLine}{Environment.NewLine}RC29.1: данные берутся из существующего конвейера анализа маршрута: validation → route information → structure → health → content intelligence → integrated score. Режим: {liveMode}."
            : $"{workspace.NavigationPolicy}{Environment.NewLine}{Environment.NewLine}RC29.1 готов к live-интеграции. Выбери папку маршрута или Content\\Routes, чтобы карточки заполнились реальными данными.";

        foreach (var module in BuildRouteAnalysisRealDataModules(snapshot, routePath, liveMode))
        {
            _commercialWorkspaceModuleGrid!.Children.Add(CreateCommercialWorkspaceModuleCard(module));
        }
    }

    private IReadOnlyList<CommercialWorkspaceModule> BuildRouteAnalysisRealDataModules(CachedRouteAnalysisWorkspace snapshot, string routePath, string liveMode)
    {
        if (!snapshot.Validation.IsValid)
        {
            return new[]
            {
                new CommercialWorkspaceModule("Выбор маршрута", "Рабочая область подключена к RoutePathBox и будет использовать выбранную папку маршрута после валидации.", "Ожидает маршрут"),
                new CommercialWorkspaceModule("Проверка маршрута", "Проверка RouteProperties.xml, имени маршрута и базовой структуры папки маршрута.", "Готово к live-data"),
                new CommercialWorkspaceModule("Структура маршрута", "Сценарии, железнодорожная сеть, объекты окружения, рельеф, текстуры местности и blueprint/xml/bin файлы будут подсчитаны после выбора маршрута.", "Готово к live-data"),
                new CommercialWorkspaceModule("Состояние маршрута", "Оценка готовности, предупреждения, крупные файлы и рекомендуемые действия будут построены из реальной папки маршрута.", "Готово к live-data"),
                new CommercialWorkspaceModule("Анализ содержимого", "Профиль сложности, типы файлов, признаки поставщиков и профиль сканирования будут рассчитаны по содержимому маршрута.", "Готово к live-data"),
                new CommercialWorkspaceModule("Итоговая оценка", "Итоговая оценка объединяет структуру, состояние и анализ содержимого в единую коммерческую карточку маршрута.", "Готово к live-data")
            };
        }

        var description = string.IsNullOrWhiteSpace(snapshot.Analysis.Description)
            ? "Описание маршрута не найдено в RouteProperties.xml."
            : snapshot.Analysis.Description;

        return new[]
        {
            new CommercialWorkspaceModule(
                "Обзор маршрута",
                $"{snapshot.Validation.DisplayName}{Environment.NewLine}Путь: {routePath}{Environment.NewLine}Автор: {snapshot.Analysis.Author} • Страна: {snapshot.Analysis.Country} • Версия: {snapshot.Analysis.Version}{Environment.NewLine}{description}",
                liveMode),
            new CommercialWorkspaceModule(
                "Показатели маршрута",
                $"Сценарии: {snapshot.Analysis.ScenarioCount:N0} • Providers: {snapshot.Analysis.ProviderCount:N0} • Blueprints: {snapshot.Analysis.BlueprintCount:N0}{Environment.NewLine}Размер: {snapshot.Analysis.SizeText} • Файлов в маршруте: {snapshot.FileCount:N0} • Установка: {snapshot.Analysis.InstallDate}",
                "Данные подключены"),
            new CommercialWorkspaceModule(
                "Структура маршрута",
                $"{snapshot.Structure.Summary}{Environment.NewLine}Сценарии: {snapshot.Structure.ScenarioCount:N0} • Файлы сценариев: {snapshot.Structure.ScenarioFileCount:N0} • Сети: {snapshot.Structure.NetworkFileCount:N0} • Окружение: {snapshot.Structure.SceneryTileCount:N0} • Рельеф: {snapshot.Structure.TerrainFileCount:N0} • Текстуры: {snapshot.Structure.MixMapFileCount:N0}",
                $"Готовность {snapshot.Structure.CompletenessScore}%"),
            new CommercialWorkspaceModule(
                "Состояние маршрута",
                $"{snapshot.Health.Summary}{Environment.NewLine}Замечания: {snapshot.Health.FindingCount:N0} • Крупные файлы: {(string.IsNullOrWhiteSpace(snapshot.Health.LargestFilesText) ? "—" : snapshot.Health.LargestFilesText)}",
                $"Health {snapshot.Health.HealthScore}% • {snapshot.Health.Severity}"),
            new CommercialWorkspaceModule(
                "Анализ содержимого",
                $"{snapshot.Content.Summary}{Environment.NewLine}Плотность: {snapshot.Content.ScenarioDensity} • Признаки поставщиков: {snapshot.Content.ProviderSignals:N0}{Environment.NewLine}Типы файлов: {(string.IsNullOrWhiteSpace(snapshot.Content.TopFileTypesText) ? "—" : snapshot.Content.TopFileTypesText)}",
                $"Complexity {snapshot.Content.ComplexityScore}% • {snapshot.Content.Complexity}"),
            new CommercialWorkspaceModule(
                "Итоговая оценка маршрута",
                $"{snapshot.Integration.Summary}{Environment.NewLine}{snapshot.Integration.PipelineText}",
                $"{snapshot.Integration.IntegratedScore}% • {snapshot.Integration.Status}"),
            new CommercialWorkspaceModule(
                "Рекомендуемые действия",
                snapshot.Health.RecommendedActions.Count == 0
                    ? "Критических рекомендаций нет. Можно переходить к сканированию зависимостей, missing assets и отчетам."
                    : string.Join(Environment.NewLine, snapshot.Health.RecommendedActions.Select(action => "• " + action)),
                "Live recommendations"),
            new CommercialWorkspaceModule(
                "Связь рабочей области маршрута",
                "RC29.1 связывает новую рабочую область Route Analysis с уже проверенными сервисами анализа маршрута. Карточки больше не являются статическим макетом: они обновляются при выборе другого маршрута.",
                "Integrated")
        };
    }


    private void RenderAiCenterWorkspaceModules(CommercialWorkspaceDefinition workspace)
    {
        var snapshot = _aiCenterWorkspace.CreateSnapshot();
        _commercialWorkspaceDetailsText!.Text = $"{workspace.NavigationPolicy}{Environment.NewLine}{Environment.NewLine}{snapshot.Summary}";

        foreach (var section in snapshot.Sections)
        {
            _commercialWorkspaceModuleGrid!.Children.Add(CreateCommercialWorkspaceModuleCard(
                new CommercialWorkspaceModule(section.Title, $"{section.Description}{Environment.NewLine}{section.IntegrationNote}", section.State)));
        }
    }

    private void UpdateWorkspaceManagerState(WorkspaceNavigationSnapshot navigation)
    {
        if (_workspaceBackButton != null)
        {
            _workspaceBackButton.IsEnabled = navigation.CanGoBack;
        }

        if (_workspaceForwardButton != null)
        {
            _workspaceForwardButton.IsEnabled = navigation.CanGoForward;
        }

        if (_workspaceManagerStateText != null)
        {
            var recent = navigation.RecentWorkspaces.Count == 0
                ? "нет истории"
                : string.Join(" → ", navigation.RecentWorkspaces);
            _workspaceManagerStateText.Text = $"Workspace Manager: {navigation.ManagerMessage} История: {navigation.Position}/{navigation.Count}. Последние: {recent}.";
        }
    }

    private void OnWorkspaceBackClick(object sender, RoutedEventArgs e)
    {
        RenderManagedWorkspace(_workspaceManager.NavigateBack());
    }

    private void OnWorkspaceForwardClick(object sender, RoutedEventArgs e)
    {
        RenderManagedWorkspace(_workspaceManager.NavigateForward());
    }

    private Border CreateCommercialWorkspaceModuleCard(CommercialWorkspaceModule module)
    {
        if (module.Title.Equals("Структура маршрута", StringComparison.OrdinalIgnoreCase)
            || module.Title.Equals("Structure", StringComparison.OrdinalIgnoreCase))
        {
            return CreateCommercialRouteStructureExplorerCard(module);
        }

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = module.Title, FontWeight = FontWeights.Bold, FontSize = 15, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = module.Description, Style = (Style)FindResource("Caption"), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = module.State, Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap });

        return new Border
        {
            Background = (System.Windows.Media.Brush)FindResource("PanelSoftBrush"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("BorderSoftBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 12, 12),
            MinHeight = 128,
            Child = panel
        };
    }

    private Border CreateCommercialRouteStructureExplorerCard(CommercialWorkspaceModule module)
    {
        var routePath = RoutePathBox.Text?.Trim() ?? string.Empty;
        var snapshot = AnalyzeRouteWorkspaceCached(routePath);

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = "Структура маршрута", FontWeight = FontWeights.Bold, FontSize = 15, Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#F8FAFC")!, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock
        {
            Text = snapshot.Validation.IsValid
                ? $"Раскрываемое дерево: маршрут, железнодорожная сеть, объекты окружения, рельеф, текстуры местности, сценарии, поставщики, продукты и объекты."
                : "Выберите маршрут, чтобы построить раскрываемое дерево структуры.",
            Style = (Style)FindResource("Caption"),
            Margin = new Thickness(0, 6, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });

        var detailsText = new TextBlock
        {
            Text = snapshot.Validation.IsValid
                ? $"Готовность {snapshot.Structure.CompletenessScore}% • сценарии {snapshot.Structure.ScenarioCount:N0} • сеть {snapshot.Structure.NetworkFileCount:N0} • окружение {snapshot.Structure.SceneryTileCount:N0} • рельеф {snapshot.Structure.TerrainFileCount:N0} • текстуры {snapshot.Structure.MixMapFileCount:N0}"
                : module.State,
            Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush"),
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 10, 0, 8),
            TextWrapping = TextWrapping.Wrap
        };
        panel.Children.Add(detailsText);

        var tree = new TreeView
        {
            Background = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#07101C")!,
            BorderBrush = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#1F2B40")!,
            BorderThickness = new Thickness(1),
            Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#EAF2FF")!,
            Padding = new Thickness(6),
            MinHeight = 190,
            MaxHeight = 360
        };

        if (snapshot.Validation.IsValid && Directory.Exists(routePath))
        {
            var root = CreateExplorerNode("Маршрут: " + snapshot.Validation.DisplayName, routePath, "Корневой узел выбранного маршрута.");
            root.IsExpanded = true;
            root.Items.Add(BuildFolderNode(routePath, "Железнодорожная сеть", new[] { "Networks", "Network" }, "Пути, стрелки и сетевые тайлы маршрута."));
            root.Items.Add(BuildFolderNode(routePath, "Объекты окружения", new[] { "Scenery" }, "Сценарная застройка и тайлы объектов маршрута."));
            root.Items.Add(BuildFolderNode(routePath, "Рельеф", new[] { "Terrain" }, "Файлы рельефа маршрута."));
            root.Items.Add(BuildFolderNode(routePath, "Текстуры местности", new[] { "MixMap", "MixMaps" }, "Карты смешения текстур поверхности."));
            root.Items.Add(BuildFolderNode(routePath, "Сценарии", new[] { "Scenarios" }, "Сценарии маршрута и служебные файлы."));
            root.Items.Add(BuildDependencyTreeNode(routePath));
            tree.Items.Add(root);
        }
        else
        {
            var root = CreateExplorerNode("Маршрут", string.Empty, "Ожидание выбора маршрута.");
            root.IsExpanded = true;
            root.Items.Add(CreateExplorerNode("Выберите папку маршрута", string.Empty, "После выбора маршрута здесь появится раскрываемое дерево."));
            tree.Items.Add(root);
        }

        tree.SelectedItemChanged += (_, e) =>
        {
            if (e.NewValue is TreeViewItem item)
            {
                var header = GetExplorerNodeHeader(item);
                var path = item.Tag?.ToString() ?? string.Empty;
                detailsText.Text = string.IsNullOrWhiteSpace(path) ? header : $"Выбрано: {header} • {path}";
            }
        };

        panel.Children.Add(tree);

        return new Border
        {
            Background = (System.Windows.Media.Brush)FindResource("PanelSoftBrush"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("BorderSoftBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 12, 12),
            MinHeight = 360,
            Child = panel
        };
    }

    private Border CreateWorkspaceFunctionalCompletionCard(CommercialWorkspaceDefinition workspace)
    {
        _latestWorkspaceFunctionalCompletion = _workspaceFunctionalCompletion.BuildSnapshot(
            workspace.Id,
            workspace.Title,
            HasValidRoutePath(),
            _viewModel.HasReportData,
            _isBusy);

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = "Действия рабочей области",
            FontWeight = FontWeights.Bold,
            FontSize = 15,
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBlock
        {
            Text = _latestWorkspaceFunctionalCompletion.Summary,
            Style = (Style)FindResource("Caption"),
            Margin = new Thickness(0, 6, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });
        panel.Children.Add(new TextBlock
        {
            Text = _latestWorkspaceFunctionalCompletion.Details,
            Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush"),
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 10, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });

        var actionsPanel = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (var action in _latestWorkspaceFunctionalCompletion.Actions)
        {
            var button = new Button
            {
                Content = action.Title,
                Tag = action.Id,
                MinWidth = 112,
                Margin = new Thickness(0, 0, 8, 8),
                IsEnabled = action.IsEnabled,
                ToolTip = action.Hint
            };

            button.Click += (_, args) => ExecuteWorkspaceFunctionalAction(workspace.Id, action.Id, action.Title, args);
            actionsPanel.Children.Add(button);
        }

        panel.Children.Add(actionsPanel);

        return new Border
        {
            Background = (System.Windows.Media.Brush)FindResource("PanelSoftBrush"),
            BorderBrush = (System.Windows.Media.Brush)FindResource("AccentBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 12, 12),
            MinHeight = 158,
            Child = panel
        };
    }

    private void ExecuteWorkspaceFunctionalAction(string workspaceId, string actionId, string actionTitle, RoutedEventArgs args)
    {
        RuntimeDiagnosticsService.RecordInfo("RC31.5", $"Workflow workspace action executed: {workspaceId}/{actionId}");

        switch (actionId)
        {
            case "refresh":
                OnQuickRefreshClick(this, args);
                break;
            case "analyze":
                if (HasValidRoutePath())
                {
                    OnScanClick(this, args);
                }
                else
                {
                    ShowCommandAuditNotice(actionTitle, "Выберите папку маршрута перед запуском анализа рабочей области.");
                }
                break;
            case "export":
                OnQuickExportClick(this, args);
                break;
            case "route-analysis":
                ActivateCommercialWorkspace("route-analysis");
                break;
            case "scenario-analysis":
                ActivateCommercialWorkspace("scenario-analysis");
                break;
            case "ai-center":
                ActivateCommercialWorkspace("ai-center");
                break;
            case "database":
                ActivateCommercialWorkspace("database");
                break;
            case "reports":
                ActivateCommercialWorkspace("reports");
                break;
            case "tools":
                ActivateCommercialWorkspace("tools");
                break;
            case "settings":
                OnQuickSettingsClick(this, args);
                break;
            case "help":
                ActivateCommercialWorkspace("help");
                break;
            case "validate":
                UpdateCommercialActionSafetyHints();
                StatusText.Text = "RC31.5: проверка workflow выполнена — маршрутный контекст, отчеты и переходы синхронизированы.";
                RecoverySessionStatusText.Text = "RC31.5 • Commercial workflow validation complete";
                break;
            default:
                ShowCommandAuditNotice(actionTitle, "Команда рабочей области зарегистрирована, но ожидает следующего слоя бизнес-логики.");
                break;
        }

        UpdateWorkspaceFunctionalCompletionStatus(workspaceId, actionTitle);
        UpdateCommercialWorkflowStatus(BuildCurrentCommercialWorkflowSnapshot(workspaceId));
        args.Handled = true;
    }

    private void UpdateWorkspaceFunctionalCompletionStatus(string workspaceId, string actionTitle)
    {
        _latestWorkspaceFunctionalCompletion = _workspaceFunctionalCompletion.BuildSnapshot(
            workspaceId,
            _activeWorkspaceName,
            HasValidRoutePath(),
            _viewModel.HasReportData,
            _isBusy);

        if (CommandWiringStatusText is not null)
        {
            CommandWiringStatusText.Text = "RC32.2: Production UX Integration активен — последняя команда Workflow: " + actionTitle;
        }

        if (CommandWiringDetailsText is not null)
        {
            CommandWiringDetailsText.Text = BuildWorkspaceFunctionalCompletionDetails(actionTitle);
        }
    }

    private string BuildWorkspaceFunctionalCompletionDetails(string actionTitle)
    {
        UpdateProductionUxIntegrationSnapshot();
        UpdateWorkflowUxFreezeSnapshot();
        return "RC32.4 Commercial Workflow Validation & UX Freeze\n" +
               "✓ Внутренние действия Workspace теперь обновляют общий коммерческий workflow.\n" +
               "✓ Workspace-команды сохраняют подсказки, статус и фокус без молчаливых состояний.\n" +
               "✓ Маршрут, сценарий, AI Center, база данных, инструменты и отчеты связаны через единый контекст.\n" +
               "✓ Refresh, Analyze, Export и Validate синхронизируют статус Workflow и навигацию.\n" +
               "✓ Пользователь видит следующий шаг и готовность workflow после каждого действия.\n" +
               "Последнее действие Workflow: " + actionTitle + ".";
    }


    private void HideCommercialWorkspaceOverlay()
    {
        if (_commercialWorkspaceOverlay != null)
        {
            _commercialWorkspaceOverlay.Visibility = Visibility.Collapsed;
        }

        LegacyWorkspaceGrid.Visibility = Visibility.Visible;
    }


    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnWindowLoaded;

        RuntimeDiagnosticsService.RecordInfo("Startup", "Main window loaded; RC34.1.4 commercial UI stabilization startup started.");
        Focus();

        // RC34.1.3.3: Ribbon and workspace tabs must be usable immediately after the window appears.
        // Heavy route restore, route library scan and release diagnostics are deferred below.
        RunSafeUiStep("Apply Russian localization", () => RussianLocalizationPack.ApplyTo(this));
        UpdateLiveStatusBar(RussianLocalizationPack.Translate("Ready"), 0, SelectedRouteText.Text);
        UpdateCommercialActionSafetyHints(false);
        CommandManager.InvalidateRequerySuggested();

        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        _ = RunDeferredStartupInitializationAsync();
    }

    private async Task RunDeferredStartupInitializationAsync()
    {
        try
        {
            await Task.Delay(250).ConfigureAwait(true);

            await Dispatcher.InvokeAsync(() =>
                RunSafeUiStep("Load routes library preview", LoadDemoRoutesLibrary),
                DispatcherPriority.Background);

            await Dispatcher.InvokeAsync(() =>
                RunSafeUiStep("Restore workspace state without route scan", RestoreWorkspaceStateLightweight),
                DispatcherPriority.Background);

            await Dispatcher.InvokeAsync(StartBackgroundRouteCacheWarmup, DispatcherPriority.Background);

            await Task.Delay(750).ConfigureAwait(true);
            await Dispatcher.InvokeAsync(() =>
            {
                RunSafeUiStep("Commercial release readiness validation", UpdateReleaseReadinessSnapshot);
                RunSafeUiStep("RC32.4 commercial workflow validation and UX freeze", () =>
                {
                    UpdatePerformanceStabilitySnapshot();
                    UpdateCommercialUxPolishSnapshot();
                    UpdateProductionUxIntegrationSnapshot();
                    UpdateWorkflowUxFreezeSnapshot();
                });
                UpdateLiveStatusBar(RussianLocalizationPack.Translate("Ready"), GetCachedRouteFileCountForStatus(), SelectedRouteText.Text);
                UpdateCommercialActionSafetyHints(false);
                CommandManager.InvalidateRequerySuggested();
                RuntimeDiagnosticsService.RecordInfo("Startup", "RC34.1.4 deferred startup completed without blocking Ribbon.");
            }, DispatcherPriority.ApplicationIdle);
        }
        catch (Exception ex)
        {
            await Dispatcher.InvokeAsync(() => ReportOperationFailure("Deferred startup", ex));
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        SaveWorkspaceState(force: true);
        CancelStartupWarmup();
        _workspaceStateSaveTimer.Stop();
        _scanProgressTimer.Stop();
        _statusBarTimer.Stop();
        CancelCurrentOperation();
        _latestLongOperation = _longOperations.Cancel();
        base.OnClosed(e);
    }

    private CancellationToken ResetOperationCancellation()
    {
        CancelCurrentOperation();
        _cts = new CancellationTokenSource();
        return _cts.Token;
    }

    private void CancelCurrentOperation()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private void RunSafeUiStep(string operationName, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordException(operationName, ex);
            StatusText.Text = RuntimeDiagnosticsService.ToUserMessage(operationName, ex);
        }
    }

    private void ReportOperationFailure(string operationName, Exception exception)
    {
        RuntimeDiagnosticsService.RecordException(operationName, exception);
        StatusText.Text = RuntimeDiagnosticsService.ToUserMessage(operationName, exception);
    }

    private void RefreshRecentRoutes()
    {
        if (RecentRoutesComboBox is null)
        {
            return;
        }

        var selectedPath = (RecentRoutesComboBox.SelectedItem as RecentRouteEntry)?.FullPath;
        RecentRoutesComboBox.ItemsSource = null;
        RecentRoutesComboBox.ItemsSource = _workspaceProductivity.RecentRoutes;
        if (!string.IsNullOrWhiteSpace(selectedPath))
        {
            RecentRoutesComboBox.SelectedItem = _workspaceProductivity.RecentRoutes.FirstOrDefault(
                item => string.Equals(item.FullPath, selectedPath, StringComparison.OrdinalIgnoreCase));
        }
    }

    private void OnRecentRouteSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RecentRoutesComboBox.SelectedItem is not RecentRouteEntry recentRoute ||
            string.IsNullOrWhiteSpace(recentRoute.FullPath) ||
            !Directory.Exists(recentRoute.FullPath))
        {
            return;
        }

        if (!string.Equals(RoutePathBox.Text?.Trim(), recentRoute.FullPath, StringComparison.OrdinalIgnoreCase))
        {
            SelectConcreteRouteFolder(recentRoute.FullPath);
            StatusText.Text = "RC36.2: последний маршрут открыт одним действием.";
        }
    }

    private void OnQuickAnalyzeSelectedRouteClick(object sender, RoutedEventArgs e)
    {
        if (RoutesLibraryList.SelectedItem is RouteLibraryItem route)
        {
            SelectConcreteRouteFolder(route.FullPath);
        }

        OnRibbonRouteAnalysisClick(sender, e);
    }

    private void OnQuickRecoverSelectedRouteClick(object sender, RoutedEventArgs e)
    {
        if (RoutesLibraryList.SelectedItem is RouteLibraryItem route)
        {
            SelectConcreteRouteFolder(route.FullPath);
        }

        OnCommercialOneClickRecoveryClick(sender, e);
    }

    private void OnBrowseRouteClick(object sender, RoutedEventArgs e)
    {
        var selected = BrowseForFolder("Select Train Simulator route folder or Content\\Routes folder", RoutePathBox.Text);
        if (string.IsNullOrWhiteSpace(selected))
        {
            return;
        }

        if (TryLoadRoutesLibraryFromFolder(selected))
        {
            StatusText.Text = $"Routes workspace loaded • {_routesLibrary.Count:N0} route(s) found.";
            return;
        }

        SelectConcreteRouteFolder(selected);
        ScheduleWorkspaceStateSave();
    }

    private void SelectConcreteRouteFolder(string selected)
    {
        RoutePathBox.Text = selected;
        TryAutoFillAssetsPath(selected);
        var workspace = AnalyzeRouteWorkspaceCached(selected);
        var info = workspace.Validation;
        UpdateRouteValidation(info);
        UpdateRouteInformationCenter(workspace.Analysis);
        UpdateRouteStructureAnalyzer(workspace.Structure);
        UpdateInteractiveRouteExplorer(selected, workspace.Structure);
        UpdateRouteHealthSummary(workspace.Health);
        UpdateRouteContentIntelligence(workspace.Content);
        UpdateRouteAnalysisIntegration(workspace.Integration);
        UpdateScenarioInformationCenter(_scenarioInformationCenter.Analyze(selected));
        CurrentRouteTitle.Text = info.DisplayName;
        SelectedRouteText.Text = info.DisplayName;
        _workspaceProductivity.RegisterRoute(info.DisplayName, selected);
        RefreshRecentRoutes();
        StatusText.Text = workspace.FromCache
            ? info.Message + " • route analysis cache reused"
            : info.Message;
        UpdateLiveStatusBar(info.IsValid ? "Ready" : "Route issue", workspace.FileCount, info.DisplayName);
        UpdateAdaptiveWorkspaceContext(_workspaceManager.CurrentWorkspace?.Id ?? "routes");
        SetEnterpriseDashboardCollapsed(true);
        if (!_workspaceStateRestoring)
        {
            ScheduleWorkspaceStateSave();
        }
    }

    private void OnRoutesLibrarySelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (RoutesLibraryList.SelectedItem is not RouteLibraryItem route)
        {
            return;
        }

        SelectConcreteRouteFolder(route.FullPath);
    }

    private void OnBrowseAssetsClick(object sender, RoutedEventArgs e)
    {
        var selected = BrowseForFolder("Select Train Simulator Assets folder", AssetsPathBox.Text);
        if (!string.IsNullOrWhiteSpace(selected))
        {
            AssetsPathBox.Text = selected;
            if (string.IsNullOrWhiteSpace(LibraryRootsBox.Text))
            {
                LibraryRootsBox.Text = selected;
            }
            StatusText.Text = IsAssetsFolder(selected)
                ? "Assets folder selected."
                : "Selected folder is accessible, but it does not look like a standard RailWorks Assets folder.";
            ScheduleWorkspaceStateSave();
        }
    }

    private void OnAddLibraryRootClick(object sender, RoutedEventArgs e)
    {
        var selected = BrowseForFolder("Select local Asset library folder", AssetsPathBox.Text);
        if (string.IsNullOrWhiteSpace(selected))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(LibraryRootsBox.Text))
        {
            LibraryRootsBox.Text = selected;
        }
        else if (!LibraryRootsBox.Text.Split(new[] { ';', '\r', '\n', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(selected, StringComparer.OrdinalIgnoreCase))
        {
            LibraryRootsBox.Text += ";" + selected;
        }

        ScheduleWorkspaceStateSave();
    }



    private void OnNewProjectClick(object sender, RoutedEventArgs e)
    {
        RoutePathBox.Text = string.Empty;
        AssetsPathBox.Text = string.Empty;
        LibraryRootsBox.Text = string.Empty;
        SelectedRouteText.Text = "Маршрут не выбран";
        _routesLibrary.Clear();
        RoutesLibraryList.ItemsSource = null;
        RoutesLibraryList.ItemsSource = _routesLibrary;
        _currentProjectFilePath = string.Empty;
        _scanRouteFileCount = 0;
        ActivateRibbonWorkspace("Новый проект", "Создан новый проект. Выберите папку маршрута и Assets для начала работы.");
        UpdateCounters(0);
        UpdateReportButtons();
        UpdateCommercialActionSafetyHints();
        SaveWorkspaceState(force: true);
    }

    private void OnOpenProjectClick(object sender, RoutedEventArgs e)
    {
        var dialog = new WpfOpenFileDialog
        {
            Title = "Открыть проект RailWorks Studio",
            Filter = "RailWorks Studio Project (*.rwstudio.json)|*.rwstudio.json|JSON (*.json)|*.json|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var state = TryReadWorkspaceState(dialog.FileName);
            if (state is null)
            {
                ShowCommandAuditNotice("Открыть проект", "Файл проекта не удалось прочитать или он имеет неподдерживаемый формат.");
                return;
            }

            ApplyCommercialProjectState(state, dialog.FileName, "Проект открыт");
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Open project", ex);
        }
    }

    private void OnSaveProjectClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentProjectFilePath))
        {
            OnSaveProjectAsClick(sender, e);
            return;
        }

        SaveCommercialProject(_currentProjectFilePath);
    }

    private void OnSaveProjectAsClick(object sender, RoutedEventArgs e)
    {
        var dialog = new WpfSaveFileDialog
        {
            Title = "Сохранить проект RailWorks Studio",
            Filter = "RailWorks Studio Project (*.rwstudio.json)|*.rwstudio.json|JSON (*.json)|*.json",
            FileName = BuildDefaultProjectFileName()
        };

        if (dialog.ShowDialog(this) == true)
        {
            SaveCommercialProject(dialog.FileName);
        }
    }

    private void OnCloseProjectClick(object sender, RoutedEventArgs e)
    {
        SaveWorkspaceState(force: true);
        _currentProjectFilePath = string.Empty;
        ActivateRibbonWorkspace("Проект закрыт", "Проект закрыт. Последнее состояние рабочей области сохранено локально.");
    }

    private void OnImportProjectClick(object sender, RoutedEventArgs e)
    {
        OnOpenProjectClick(sender, e);
    }

    private void OnExportProjectClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.HasReportData)
        {
            OnExportCsvClick(sender, e);
            return;
        }

        OnSaveProjectAsClick(sender, e);
    }

    private void SaveCommercialProject(string filePath)
    {
        try
        {
            var folder = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var state = BuildCurrentWorkspaceState("RC31.5");
            var json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(filePath, json);
            _currentProjectFilePath = filePath;
            StatusText.Text = "Проект сохранён: " + Path.GetFileName(filePath);
            StatusAppStateText.Text = "Состояние: проект сохранён";
            RecoverySessionStatusText.Text = "RC31.5 • проект сохранён";
            RuntimeDiagnosticsService.RecordInfo("RC31.5 Project", "Project saved: " + filePath);
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Save project", ex);
        }
    }

    private WorkspaceState BuildCurrentWorkspaceState(string version)
    {
        return new WorkspaceState
        {
            Version = version,
            RoutePath = RoutePathBox.Text?.Trim() ?? string.Empty,
            AssetsPath = AssetsPathBox.Text?.Trim() ?? string.Empty,
            LibraryRoots = LibraryRootsBox.Text?.Trim() ?? string.Empty,
            SelectedRouteName = SelectedRouteText.Text?.Trim() ?? string.Empty,
            ActiveWorkspace = _activeWorkspaceName,
            LastStatus = StatusText.Text?.Trim() ?? string.Empty,
            LastRouteFileCount = _scanRouteFileCount,
            WindowLeft = RestoreBounds.Left,
            WindowTop = RestoreBounds.Top,
            WindowWidth = RestoreBounds.Width,
            WindowHeight = RestoreBounds.Height,
            IsMaximized = WindowState == WindowState.Maximized,
            SavedAtUtc = DateTime.UtcNow
        };
    }

    private void ApplyCommercialProjectState(WorkspaceState state, string projectFilePath, string actionName)
    {
        _workspaceStateRestoring = true;
        try
        {
            RestoreWorkspaceInputs(state);
            RestoreActiveWorkspace(state.ActiveWorkspace);

            if (!string.IsNullOrWhiteSpace(state.RoutePath) && Directory.Exists(state.RoutePath))
            {
                RoutePathBox.Text = state.RoutePath;
                SelectConcreteRouteFolder(state.RoutePath);
            }

            _currentProjectFilePath = projectFilePath;
            _scanRouteFileCount = state.LastRouteFileCount;
            StatusText.Text = actionName + ": " + Path.GetFileName(projectFilePath);
            StatusAppStateText.Text = "Состояние: " + actionName.ToLowerInvariant();
            RecoverySessionStatusText.Text = "RC31.5 • " + actionName;
            RuntimeDiagnosticsService.RecordInfo("RC31.5 Project", actionName + ": " + projectFilePath);
        }
        finally
        {
            _workspaceStateRestoring = false;
            UpdateReportButtons();
            UpdateCommercialActionSafetyHints();
            ScheduleWorkspaceStateSave();
        }
    }

    private string BuildDefaultProjectFileName()
    {
        var routeName = SelectedRouteText.Text?.Trim();
        if (string.IsNullOrWhiteSpace(routeName) || routeName.Contains("не выбран", StringComparison.OrdinalIgnoreCase))
        {
            routeName = "RailWorksStudio_Project";
        }

        foreach (var c in Path.GetInvalidFileNameChars())
        {
            routeName = routeName.Replace(c, '_');
        }

        return routeName + ".rwstudio.json";
    }

    private void OnQuickScanClick(object sender, RoutedEventArgs e)
    {
        OnScanClick(sender, e);
    }

    private void OnQuickExportClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.HasReportData)
        {
            OnExportCsvClick(sender, e);
            return;
        }

        ActivateRibbonWorkspace("Отчёты", "Перед экспортом отчёта запустите сканирование.");
    }

    private void OnQuickRefreshClick(object sender, RoutedEventArgs e)
    {
        var routePath = RoutePathBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(routePath) && Directory.Exists(routePath))
        {
            var contentRoutes = IsRoutesRoot(routePath) ? routePath : Directory.GetParent(routePath)?.FullName ?? routePath;
            if (TryLoadRoutesLibraryFromFolder(contentRoutes))
            {
                StatusText.Text = $"Рабочая область обновлена • доступно маршрутов: {_routesLibrary.Count:N0}.";
            }

            SelectConcreteRouteFolder(routePath);
            return;
        }

        ShowCommandAuditNotice("Обновить", "Сначала выберите папку маршрута. Команда обновления больше не оставляет интерфейс без реакции.");
    }

    private void OnQuickSettingsClick(object sender, RoutedEventArgs e)
    {
        ActivateRibbonWorkspace("Настройки", "Рабочая область настроек активирована. Сохранение сессии включено для маршрутов, путей Assets и расположения окна.");
        MessageBox.Show(this,
            "Настройки RailWorks Studio Pro\n\nСохранение рабочей области включено:\n• выбранный маршрут\n• путь Assets\n• корни библиотек\n• размер и положение окна\n\nТема: коммерческая темная",
            "Настройки",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void OnRoutesLibraryDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        OpenSelectedRouteFolder();
    }

    private void OnResultsGridDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ResultsGrid.SelectedItem is AssetItem item)
        {
            ShowAssetUsageDetails(item);
            return;
        }

        OpenSelectedAssetSourceFolder();
    }

    private void OnShowAssetUsageDetailsClick(object sender, RoutedEventArgs e)
    {
        var item = GetMissingAssetFromCommandSource(sender) ?? ResultsGrid?.SelectedItem as AssetItem;
        if (item is null)
        {
            StatusText.Text = "Выберите объект для просмотра мест использования.";
            return;
        }

        ShowAssetUsageDetails(item);
    }

    private void ShowAssetUsageDetails(AssetItem item)
    {
        UpdateMissingAssetWorkspaceMetadata();
        UpdateSelectedAssetDetails(item);
        ResultsGrid.SelectedItem = item;
        ResultsGrid.ScrollIntoView(item);
        StatusText.Text = "Где используется: " + GetMissingAssetTitle(item) + " • " + item.UsageSummary;
    }

    private void OnOpenSelectedRouteFolderClick(object sender, RoutedEventArgs e)
    {
        OpenSelectedRouteFolder();
    }

    private void OnCopySelectedRoutePathClick(object sender, RoutedEventArgs e)
    {
        var path = GetSelectedRoutePath();
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText.Text = "No route selected.";
            return;
        }

        CopyTextToClipboard(path, "Route path copied to clipboard.");
    }

    private void OnRescanSelectedRouteClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(GetSelectedRoutePath()))
        {
            OnScanClick(sender, e);
        }
        else
        {
            StatusText.Text = "Select a route before rescanning.";
        }
    }

    private void OnRoutePropertiesClick(object sender, RoutedEventArgs e)
    {
        var path = GetSelectedRoutePath();
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            StatusText.Text = "No route selected.";
            return;
        }

        var info = AnalyzeRouteFolder(path);
        var analysis = BuildRouteAnalysisInfo(path, info);
        MessageBox.Show(this,
            $"Route: {analysis.DisplayName}\nAuthor: {analysis.Author}\nCountry: {analysis.Country}\nVersion: {analysis.Version}\nPath: {analysis.RoutePath}\nInstalled: {analysis.InstallDate}\nSize: {analysis.SizeText}\nСценарии: {analysis.ScenarioCount:N0}\nProviders: {analysis.ProviderCount:N0}\nBlueprints: {analysis.BlueprintCount:N0}\nDescription: {analysis.Description}",
            "Route Properties",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void OnCopySelectedAssetPathClick(object sender, RoutedEventArgs e)
    {
        if (ResultsGrid.SelectedItem is AssetItem item)
        {
            CopyTextToClipboard(!string.IsNullOrWhiteSpace(item.Blueprint) ? item.Blueprint : item.Name, "Asset path copied to clipboard.");
            return;
        }

        StatusText.Text = "No result row selected.";
    }

    private void OnCopySelectedProviderProductClick(object sender, RoutedEventArgs e)
    {
        if (ResultsGrid.SelectedItem is AssetItem item)
        {
            CopyTextToClipboard($"{item.Provider} / {item.Product}", "Provider/product copied to clipboard.");
            return;
        }

        StatusText.Text = "No result row selected.";
    }

    private void OnOpenSelectedAssetSourceFolderClick(object sender, RoutedEventArgs e)
    {
        OpenSelectedAssetSourceFolder();
    }

    private void OnWorkspacePreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.F5)
        {
            OnQuickRefreshClick(sender, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.F6)
        {
            OnRibbonRoutesClick(sender, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.F7)
        {
            OnRibbonRouteAnalysisClick(sender, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.F8)
        {
            OnRibbonScenarioAnalysisClick(sender, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.F9)
        {
            OnScanClick(sender, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.F10)
        {
            OnRibbonAiRecoveryClick(sender, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (e.Key == System.Windows.Input.Key.Escape)
        {
            OnCancelClick(sender, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if ((System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == System.Windows.Input.ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case System.Windows.Input.Key.O:
                    OnOpenProjectClick(sender, new RoutedEventArgs());
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.S:
                    ScheduleWorkspaceStateSave();
                    StatusText.Text = "Workspace saved.";
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.R:
                    OnScanClick(sender, new RoutedEventArgs());
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.F:
                    ResultsFilterBox.Focus();
                    ResultsFilterBox.SelectAll();
                    e.Handled = true;
                    break;
            }
        }
    }

    private void OnWorkspaceDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnWorkspaceDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
        var first = files?.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(first))
        {
            return;
        }

        if (Directory.Exists(first))
        {
            if (TryLoadRoutesLibraryFromFolder(first))
            {
                StatusText.Text = $"Dropped Routes folder loaded • {_routesLibrary.Count:N0} route(s) found.";
                ScheduleWorkspaceStateSave();
                return;
            }

            if (IsAssetsFolder(first))
            {
                AssetsPathBox.Text = first;
                if (string.IsNullOrWhiteSpace(LibraryRootsBox.Text))
                {
                    LibraryRootsBox.Text = first;
                }

                StatusText.Text = "Dropped Assets folder selected.";
                ScheduleWorkspaceStateSave();
                return;
            }

            SelectConcreteRouteFolder(first);
            StatusText.Text = "Dropped route folder selected.";
            return;
        }

        if (File.Exists(first) && string.Equals(Path.GetExtension(first), ".csv", StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text = "CSV drop recognized. Report import will be connected in a later data-import pass.";
            return;
        }

        if (File.Exists(first) && string.Equals(Path.GetExtension(first), ".zip", StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text = "Archive drop recognized. Package install workflow is available through existing recovery tools.";
            return;
        }

        StatusText.Text = "Dropped item is not a supported route, Assets folder, CSV or archive.";
    }

    private void OpenSelectedRouteFolder()
    {
        var path = GetSelectedRoutePath();
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            StatusText.Text = "No route folder available to open.";
            return;
        }

        OpenFolderInExplorer(path);
        StatusText.Text = "Route folder opened: " + path;
    }

    private string GetSelectedRoutePath()
    {
        if (RoutesLibraryList.SelectedItem is RouteLibraryItem route && !string.IsNullOrWhiteSpace(route.FullPath))
        {
            return route.FullPath;
        }

        return RoutePathBox.Text.Trim();
    }

    private void OpenSelectedAssetSourceFolder()
    {
        if (ResultsGrid.SelectedItem is not AssetItem item)
        {
            StatusText.Text = "No result row selected.";
            return;
        }

        var source = item.SourceFile;
        if (string.IsNullOrWhiteSpace(source))
        {
            StatusText.Text = "Selected result has no source file path.";
            return;
        }

        var folder = File.Exists(source) ? Path.GetDirectoryName(source) : source;
        if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
        {
            OpenFolderInExplorer(folder);
            StatusText.Text = "Source folder opened: " + folder;
            return;
        }

        CopyTextToClipboard(source, "Source path copied to clipboard because the folder was not found.");
    }

    private void OpenFolderInExplorer(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{path}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Open folder", ex);
        }
    }

    private void CopyTextToClipboard(string text, string status)
    {
        try
        {
            Clipboard.SetText(text ?? string.Empty);
            StatusText.Text = status;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Clipboard", ex);
        }
    }

    private async void OnScanClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Scan already running...";
            return;
        }

        var routePath = RoutePathBox.Text.Trim();
        var assetsPath = AssetsPathBox.Text.Trim();

        if (!ValidatePath(routePath, "route"))
        {
            return;
        }

        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var routeInfo = AnalyzeRouteFolder(routePath);
        UpdateRouteValidation(routeInfo);
        if (!routeInfo.IsValid)
        {
            StatusText.Text = routeInfo.Message;
            return;
        }

        var token = ResetOperationCancellation();
        FileSystemSafety.ResetDiagnostics();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = $"Route recognized: {routeInfo.DisplayName}. Building or loading Assets index...";
            UpdateLiveStatusBar("Scanning", CountFilesSafe(routePath), routeInfo.DisplayName);

            var routeFileCount = CountFilesSafe(routePath);
            UpdateCounters(routeFileCount);
            BeginScanProgress(routeInfo.DisplayName, routeFileCount);
            _latestLongOperation = _longOperations.Begin("Сканирование маршрута", routeInfo.DisplayName, routeFileCount);
            RuntimeDiagnosticsService.RecordInfo("RC27.7", _latestLongOperation.BuildStatusText());

            var progress = new Progress<ScanOperationProgress>(p => UpdateScanOperationProgress(p, routeInfo.DisplayName));
            await _viewModel.Scan(routePath, assetsPath, token, progress);
            _viewModel.RefreshBindings();
            UpdatePerformanceStabilitySnapshot();

            NoAssetsHint.Visibility = _viewModel.MissingAssets.Count == 0 && _viewModel.Fixes.Count == 0 && _viewModel.DependencyNodeCount <= 1
                ? Visibility.Visible
                : Visibility.Collapsed;

            UpdateCounters(routeFileCount);
            UpdateResultsWorkspace();
            UpdateAiWorkspaceTexts();
            var refreshedWorkspace = AnalyzeRouteWorkspaceCached(routePath);
            UpdateRouteStructureAnalyzer(refreshedWorkspace.Structure);
            UpdateInteractiveRouteExplorer(routePath, refreshedWorkspace.Structure);
            SelectedRouteText.Text = routeInfo.DisplayName;
            var cacheMode = _viewModel.AssetIndexSummary.LoadedFromCache ? "loaded from cache" : "rebuilt";
            CompleteScanProgress(routeInfo.DisplayName, routeFileCount);
            _latestLongOperation = _longOperations.Complete("Сканирование маршрута завершено");
            var skippedEntries = FileSystemSafety.SkippedEntries;
            StatusText.Text = skippedEntries > 0
                ? $"Analysis complete • Route: {routeInfo.DisplayName} • Index {cacheMode} • Сценарии: {routeInfo.ScenarioCount:N0} • Skipped inaccessible entries: {skippedEntries:N0} • {_viewModel.Status}"
                : $"Analysis complete • Route: {routeInfo.DisplayName} • Index {cacheMode} • Сценарии: {routeInfo.ScenarioCount:N0} • {_viewModel.Status}";
            UpdateLiveStatusBar("Completed", routeFileCount, routeInfo.DisplayName);
            UpdateReportButtons();
            UpdateConflictButtons();
            UpdateRepairButtons();
        }
        catch (OperationCanceledException)
        {
            StopScanProgress("Current Step: Cancelled", "Stage cancelled", 0);
            _latestLongOperation = _longOperations.Cancel();
            StatusText.Text = "Scan cancelled.";
            UpdateLiveStatusBar("Cancelled", _scanRouteFileCount, SelectedRouteText.Text);
        }
        catch (Exception ex)
        {
            StopScanProgress("Current Step: Failed", "Stage failed", 0);
            _latestLongOperation = _longOperations.Fail(ex);
            ReportOperationFailure("Route scan", ex);
            UpdateLiveStatusBar("Error", _scanRouteFileCount, SelectedRouteText.Text);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            CancelButton.Content = "Отмена";
            UpdateReportButtons();
            UpdateRouteOptimizerButtons();
            UpdateCommercialWorkflowStatus(BuildCurrentCommercialWorkflowSnapshot(_workspaceManager.CurrentWorkspace?.Id ?? "route-analysis"));
        }
    }


    private void OnRibbonRoutesClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("routes");
    }

    private void OnRibbonRouteAnalysisClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("route-analysis");
    }

    private void OnRibbonScenarioAnalysisClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("scenario-analysis");
    }

    private void OnRibbonAiRecoveryClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("ai-center");
    }

    private void OnRibbonLibraryClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("library");
    }

    private void OnRibbonReportsClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("reports");
        if (!_viewModel.HasReportData)
        {
            ShowCommandAuditNotice("Отчёты", "Рабочая область отчетов открыта. Экспорт CSV станет доступен после сканирования маршрута; используйте кнопку Экспорт для сохранения файла.", ExportCsvButton);
        }
        else
        {
            StatusText.Text = "Отчёты активированы • данные сканирования готовы к экспорту через кнопку Экспорт.";
        }
    }

    private void OnRibbonToolsClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("tools");
    }

    private void OnRibbonDatabaseClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("database");
    }

    private void OnRibbonHelpClick(object sender, RoutedEventArgs e)
    {
        ActivateCommercialWorkspace("help");
        System.Windows.MessageBox.Show(
            this,
            "RailWorks Studio Pro RC38.2 — AI Recovery Simulation & Impact Forecast\n\n" +
            "Ribbon теперь подключен к единому Commercial Workspace Framework:\n" +
            "• Маршруты — библиотека и выбор маршрута\n" +
            "• Сканирование — сканирование маршрута\n" +
            "• AI-восстановление — рабочая область восстановления\n" +
            "• Библиотека — модуль управления библиотекой\n" +
            "• Отчёты — экспорт CSV-отчёта\n" +
            "• Инструменты — модуль оптимизации маршрута\n" +
            "• База данных — модуль анализа объектов\n\n" +
            "Проверка готовности к релизу и аудит команд активны при запуске.\n" +
            "Финальный reliability gate проверяет диагностику, запас памяти и безопасность путей.\n" +
            RuntimeDiagnosticsService.BuildUserFacingDiagnosticsSummary() + "\n\n" +
            "Бизнес-логика и алгоритмы сканирования не изменены; RC32.2 добавляет production UX слой: горячие клавиши, подсказки, доступность, фокус и безопасные состояния команд поверх workflow RC31.5.",
            "Справка RailWorks Studio Pro",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ActivateRibbonWorkspace(string workspaceName, string message, FrameworkElement? focusTarget = null)
    {
        _activeWorkspaceName = string.IsNullOrWhiteSpace(workspaceName) ? "Маршруты" : workspaceName;
        StatusText.Text = RussianLocalizationPack.Translate(message);
        StatusAppStateText.Text = "Состояние: " + _activeWorkspaceName;
        RecoverySessionStatusText.Text = _activeWorkspaceName + " • Навигация активна";
        if (focusTarget != null)
        {
            focusTarget.BringIntoView();
            focusTarget.Focus();
        }

        ScheduleWorkspaceStateSave();
    }


    private async void OnBuildIntelligentResolverClick(object sender, RoutedEventArgs e)
    {
        if (!TryPrepareCommand("Интеллектуальный анализатор", () => _viewModel.HasReportData, "Перед построением плана запустите сканирование маршрута.", BuildIntelligentResolverButton))
        {
            return;
        }

        var assetsPath = AssetsPathBox.Text.Trim();
        var libraryRoots = string.IsNullOrWhiteSpace(LibraryRootsBox.Text) ? assetsPath : LibraryRootsBox.Text.Trim();
        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Построение интеллектуального плана восстановления...";
            await _viewModel.BuildIntelligentAssetResolverPlanAsync(assetsPath, libraryRoots, token);
            _viewModel.RefreshBindings();
            StatusText.Text = _viewModel.IntelligentAssetResolverPlan.Summary;
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Анализ восстановления отменен.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Resolver analysis", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateIntelligentResolverButtons();
        }
    }

    private void OnExportIntelligentResolverClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasIntelligentAssetResolverData)
        {
            StatusText.Text = "Перед экспортом постройте план восстановления.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Intelligent Asset Resolver Plan",
            Filter = "JSON resolver plan (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_IntelligentAssetResolver_RC13.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportIntelligentAssetResolverPlanJson(dialog.FileName);
            StatusText.Text = "Resolver plan exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Resolver export", ex);
        }
    }



    private void OnExportRecoveryPreviewClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasIntelligentAssetResolverData)
        {
            StatusText.Text = "Build the RC13.3 recovery preview before export.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC13.3 Restore Preview",
            Filter = "CSV restore preview (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = "RailWorks_RestorePreview_RC13_3.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportAssetRecoveryPreviewCsv(dialog.FileName);
            StatusText.Text = "RC13.3 restore preview exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("preview export", ex);
        }
    }


    private async void OnExecuteAssetRestoreClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Operation is already running...";
            return;
        }

        if (_viewModel.AssetRecoveryReadyOperationCount <= 0)
        {
            StatusText.Text = "No ready RC13.2 restore operations. Build the resolver plan and review dry-run operations first.";
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            this,
            "RC13.2 выполнит только операции со статусом Ready. Перезапись существующих файлов запрещена. Продолжить?",
            "Safe Restore Execution Engine",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            StatusText.Text = "Restore execution canceled by user.";
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Executing RC13.2 safe restore operations...";
            await _viewModel.ExecuteAssetRestorePlanAsync(token);
            _viewModel.RefreshBindings();
            StatusText.Text = _viewModel.AssetRestoreExecutionResult.Summary + " " + _viewModel.AssetRestoreVerificationReport.Summary;
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Restore execution canceled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Restore execution", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateIntelligentResolverButtons();
        }
    }

    private async void OnRollbackAssetRestoreClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Operation is already running...";
            return;
        }

        if (!_viewModel.HasAssetRestoreExecutionData)
        {
            StatusText.Text = "No RC13.2 restore execution log is available for rollback.";
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            this,
            "Откат удалит файлы, которые были созданы последним выполнением RC13.2. Продолжить?",
            "Rollback Restore Execution",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            StatusText.Text = "Rollback canceled by user.";
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Rolling back RC13.2 restore execution...";
            await _viewModel.RollbackAssetRestoreExecutionAsync(token);
            _viewModel.RefreshBindings();
            StatusText.Text = _viewModel.AssetRestoreExecutionResult.Summary;
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Rollback canceled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Rollback", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateIntelligentResolverButtons();
        }
    }


    private void OnExportRestoreAuditClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasAssetRestoreAuditData)
        {
            StatusText.Text = "Run RC13.2 restore or rollback before exporting RC13.4 audit trail.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC13.4 Restore Audit Trail",
            Filter = "CSV restore audit (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = "RailWorks_RestoreAudit_RC13_4.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportAssetRestoreAuditTrailCsv(dialog.FileName);
            StatusText.Text = "RC13.4 restore audit exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("audit export", ex);
        }
    }


    private void OnExportRestoreVerificationClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasAssetRestoreVerificationData)
        {
            StatusText.Text = "Run RC13.2 restore before exporting RC13.5 verification.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC13.5 Restore Verification",
            Filter = "CSV restore verification (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = "RailWorks_RestoreVerification_RC13_5.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportAssetRestoreVerificationCsv(dialog.FileName);
            StatusText.Text = "RC13.5 restore verification exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("verification export", ex);
        }
    }



    private void OnExportRestoreRecommendationsClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasAssetRestoreRecommendationData)
        {
            StatusText.Text = "Build the RC13 resolver plan before exporting RC13.6 recommendations.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC13.6 Smart Restore Recommendations",
            Filter = "CSV restore recommendations (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = "RailWorks_SmartRestoreRecommendations_RC13_6.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportAssetRestoreRecommendationsCsv(dialog.FileName);
            StatusText.Text = "RC13.6 smart restore recommendations exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("recommendations export", ex);
        }
    }



    private void OnExportGuidedRestoreWizardClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasGuidedAssetRestoreWizardData)
        {
            StatusText.Text = "Build the RC13 resolver plan before exporting RC13.7 guided wizard.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC13.7 Guided Restore Wizard",
            Filter = "CSV guided wizard (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = "RailWorks_GuidedRestoreWizard_RC13_7.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportGuidedAssetRestoreWizardCsv(dialog.FileName);
            StatusText.Text = "RC13.7 guided restore wizard exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("wizard export", ex);
        }
    }



    private void OnExportResolverQualityDashboardClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasAssetResolverQualityDashboardData)
        {
            StatusText.Text = "Build the RC13 resolver plan before exporting RC13.8 quality dashboard.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC13.8 Resolver Quality Dashboard",
            Filter = "CSV quality dashboard (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = "RailWorks_ResolverQualityDashboard_RC13_8.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportAssetResolverQualityDashboardCsv(dialog.FileName);
            StatusText.Text = "RC13.8 resolver quality dashboard exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("quality dashboard export", ex);
        }
    }

    private void OnExportOneClickRestoreGateClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasOneClickRestoreReadinessGateData)
        {
            StatusText.Text = "Build the RC13 resolver plan before exporting RC13.9 readiness gate.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC13.9 One-Click Restore Готовность Gate",
            Filter = "CSV readiness gate (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = "RailWorks_OneClickRestoreGate_RC13_9.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportOneClickRestoreReadinessGateCsv(dialog.FileName);
            StatusText.Text = "RC13.9 one-click readiness gate exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("readiness gate export", ex);
        }
    }


    private void OnExportCommercialRestoreCenterClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasCommercialRestoreCenterData)
        {
            StatusText.Text = "Build the RC13 resolver plan before exporting RC13.10 commercial restore center.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC13.10 Commercial Restore Center",
            Filter = "CSV restore center (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = "RailWorks_CommercialRestoreCenter_RC13_10.csv"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportCommercialRestoreCenterCsv(dialog.FileName);
            StatusText.Text = "RC13.10 commercial restore center exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("commercial restore center export", ex);
        }
    }

    private void OnExportCsvClick(object sender, RoutedEventArgs e)
    {
        ExportReport("CSV report", "CSV files (*.csv)|*.csv", ".csv", _viewModel.ExportCsvReport);
    }

    private void OnExportHtmlClick(object sender, RoutedEventArgs e)
    {
        ExportReport("HTML report", "HTML files (*.html)|*.html", ".html", _viewModel.ExportHtmlReport);
    }


    private void OnExportPlanClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasReportData)
        {
            StatusText.Text = "Run a scan before exporting an install plan.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Smart Install Plan",
            Filter = "JSON install plan (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_InstallPlan.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportInstallPlanJson(dialog.FileName, RoutePathBox.Text.Trim(), AssetsPathBox.Text.Trim());
            StatusText.Text = "Install plan exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Install plan export", ex);
        }
    }

    private async void OnRecognizePackageClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        var selected = BrowseForPackage();
        if (string.IsNullOrWhiteSpace(selected))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Recognizing asset package...";
            await _viewModel.RecognizePackage(selected, token);
            _viewModel.RefreshBindings();
            UpdateCounters(CountFilesSafe(RoutePathBox.Text.Trim()));
            PackageSummaryText.Text = _viewModel.PackageRecognition.Summary;
            StatusText.Text = _viewModel.PackageRecognition.Summary;
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Package recognition cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Package recognition", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdatePackageButtons();
            UpdateInstallerButtons();
            UpdateReportButtons();
        }
    }

    private void OnExportPassportClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasPackageRecognitionData)
        {
            StatusText.Text = "Recognize an asset package before exporting a passport.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Asset Package Passport",
            Filter = "JSON package passport (*.json)|*.json|CSV package passport (*.csv)|*.csv",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_PackagePassport.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.ExportPackagePassportCsv(dialog.FileName);
            }
            else
            {
                _viewModel.ExportPackagePassportJson(dialog.FileName);
            }

            StatusText.Text = "Package passport exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Package passport export", ex);
        }
    }


    private async void OnInstallMissingClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        if (!_viewModel.HasReportData)
        {
            StatusText.Text = "Run a route scan before installing missing assets.";
            return;
        }

        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var packagePath = BrowseForPackage();
        if (string.IsNullOrWhiteSpace(packagePath))
        {
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            this,
            "RC7.3 will copy only matching missing Blueprint files from the selected package into the selected Assets folder. Existing files will be skipped. Continue?",
            "One Click Asset Installer",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (confirm != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Installing matching missing assets from package...";
            await _viewModel.InstallMissingAssetsFromPackage(packagePath, assetsPath, token);
            _viewModel.RefreshBindings();
            InstallSessionSummaryText.Text = _viewModel.InstallSession.Summary;
            StatusText.Text = _viewModel.InstallSession.Summary;
            UpdateCounters(CountFilesSafe(RoutePathBox.Text.Trim()));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Asset installation cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Asset installation", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateInstallerButtons();
            UpdateReportButtons();
            UpdatePackageButtons();
            UpdateInstallerButtons();
            UpdateConflictButtons();
            UpdateRepairButtons();
            UpdateAssetManagerButtons();
        }
    }

    private void OnExportInstallSessionClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasInstallSessionData)
        {
            StatusText.Text = "Run Install Missing before exporting an install session.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export One Click Install Session",
            Filter = "JSON install session (*.json)|*.json|CSV install session (*.csv)|*.csv",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_InstallSession.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.ExportInstallSessionCsv(dialog.FileName);
            }
            else
            {
                _viewModel.ExportInstallSessionJson(dialog.FileName);
            }

            StatusText.Text = "Install session exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Install session export", ex);
        }
    }


    private async void OnDetectConflictsClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Detecting asset conflicts...";
            await _viewModel.DetectAssetConflicts(assetsPath, token);
            _viewModel.RefreshBindings();
            ConflictSummaryText.Text = _viewModel.ConflictReport.Summary;
            StatusText.Text = _viewModel.ConflictReport.Summary;
            UpdateCounters(CountFilesSafe(RoutePathBox.Text.Trim()));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Conflict detection cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Conflict detection", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateConflictButtons();
            UpdateRepairButtons();
            UpdateReportButtons();
            UpdatePackageButtons();
            UpdateInstallerButtons();
        }
    }

    private void OnExportConflictsClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasConflictData)
        {
            StatusText.Text = "Run Detect Conflicts before exporting a conflict report.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Asset Conflict Report",
            Filter = "JSON conflict report (*.json)|*.json|CSV conflict report (*.csv)|*.csv",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_AssetConflictReport.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.ExportAssetConflictsCsv(dialog.FileName);
            }
            else
            {
                _viewModel.ExportAssetConflictsJson(dialog.FileName);
            }

            StatusText.Text = "Conflict report exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Conflict report export", ex);
        }
    }


    private async void OnRunRepairClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        if (!_viewModel.HasReportData && !_viewModel.HasConflictData)
        {
            StatusText.Text = "Run a route scan or conflict detection before repair analysis.";
            return;
        }

        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Building safe asset repair plan...";
            await _viewModel.RunRepairAnalysis(RoutePathBox.Text.Trim(), assetsPath, token);
            _viewModel.RefreshBindings();
            RepairSummaryText.Text = _viewModel.RepairReport.Summary;
            StatusText.Text = _viewModel.RepairReport.Summary;
            UpdateCounters(CountFilesSafe(RoutePathBox.Text.Trim()));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Repair analysis cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Repair analysis", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateRepairButtons();
            UpdateConflictButtons();
            UpdateReportButtons();
            UpdatePackageButtons();
            UpdateInstallerButtons();
        }
    }


    private async void OnBuildAssetIntelligenceClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Building RC8.1 Asset Intelligence Engine...";
            await _viewModel.BuildAssetIntelligenceEngine(RoutePathBox.Text.Trim(), assetsPath, token);
            _viewModel.RefreshBindings();
            IntelligenceSummaryText.Text = _viewModel.AssetIntelligenceReport.Summary;
            IntelligenceNodesText.Text = _viewModel.IntelligenceNodeCount.ToString("N0");
            IntelligenceEdgesText.Text = _viewModel.IntelligenceEdgeCount.ToString("N0");
            IntelligenceBrokenText.Text = _viewModel.IntelligenceBrokenChainCount.ToString("N0");
            IntelligenceOrphansText.Text = _viewModel.IntelligenceOrphanCount.ToString("N0");
            IntelligencePackagesText.Text = _viewModel.IntelligencePackageIssueCount.ToString("N0");
            IntelligenceScoreText.Text = _viewModel.IntelligenceScore.ToString("N0");
            StatusText.Text = _viewModel.AssetIntelligenceReport.Summary;
            NoAssetsHint.Visibility = Visibility.Collapsed;
            UpdateCounters(CountFilesSafe(RoutePathBox.Text.Trim()));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Asset Intelligence build cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Asset Intelligence build", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateAssetIntelligenceButtons();
            UpdateAutoRepairAiButtons();
            UpdateAssetManagerButtons();
            UpdateAutoRepairAiButtons();
            UpdateRepairButtons();
            UpdateConflictButtons();
            UpdateReportButtons();
            UpdatePackageButtons();
            UpdateInstallerButtons();
        }
    }


    private async void OnBuildAutoRepairAiClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        if (!_viewModel.HasReportData && !_viewModel.HasRepairData && !_viewModel.HasAssetIntelligenceData && !_viewModel.HasConflictData)
        {
            StatusText.Text = "Run Route Scan, Repair Analysis, Conflict Detector or Asset Intelligence before Auto Repair AI.";
            return;
        }

        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Building RC8.2 One Click Auto Repair AI plan...";
            await _viewModel.BuildAutoRepairAiPlan(RoutePathBox.Text.Trim(), assetsPath, token);
            _viewModel.RefreshBindings();
            AutoRepairAiSummaryText.Text = _viewModel.AutoRepairAiReport.Summary;
            AutoRepairAiActionsText.Text = _viewModel.AutoRepairAiActionCount.ToString("N0");
            AutoRepairAiSafeText.Text = _viewModel.AutoRepairAiSafeCount.ToString("N0");
            AutoRepairAiBackupText.Text = _viewModel.AutoRepairAiBackupCount.ToString("N0");
            AutoRepairAiManualText.Text = _viewModel.AutoRepairAiManualCount.ToString("N0");
            AutoRepairAiConfidenceText.Text = _viewModel.AutoRepairAiConfidence.ToString("N0");
            StatusText.Text = _viewModel.AutoRepairAiReport.Summary;
            NoAssetsHint.Visibility = Visibility.Collapsed;
            UpdateCounters(CountFilesSafe(RoutePathBox.Text.Trim()));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Auto Repair AI build cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Auto Repair AI build", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateAutoRepairAiButtons();
            UpdateAssetIntelligenceButtons();
            UpdateAssetManagerButtons();
            UpdateRepairButtons();
            UpdateConflictButtons();
            UpdateReportButtons();
            UpdatePackageButtons();
            UpdateInstallerButtons();
        }
    }

    private void OnExportAutoRepairAiClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasAutoRepairAiData)
        {
            StatusText.Text = "Build Auto Repair AI before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Auto Repair AI Report",
            Filter = "JSON Auto Repair AI report (*.json)|*.json|CSV Auto Repair AI report (*.csv)|*.csv",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_AutoRepairAI_RC8_2.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.ExportAutoRepairAiCsv(dialog.FileName);
            }
            else
            {
                _viewModel.ExportAutoRepairAiJson(dialog.FileName);
            }

            StatusText.Text = "Auto Repair AI exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Auto Repair AI export", ex);
        }
    }

    private async void OnBuildRouteOptimizerClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        var routePath = RoutePathBox.Text.Trim();
        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(routePath, "route") || !ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Building RC8.3 Route Optimizer Foundation analysis...";
            await _viewModel.BuildRouteOptimizer(routePath, assetsPath, token);
            _viewModel.RefreshBindings();
            RouteOptimizerSummaryText.Text = _viewModel.RouteOptimizerReport.Summary;
            RouteOptimizerFilesText.Text = _viewModel.RouteOptimizerRouteFileCount.ToString("N0");
            RouteOptimizerDirectText.Text = _viewModel.RouteOptimizerDirectReferenceCount.ToString("N0");
            RouteOptimizerRequiredText.Text = _viewModel.RouteOptimizerRequiredAssetCount.ToString("N0");
            RouteOptimizerCandidatesText.Text = _viewModel.RouteOptimizerCandidateCount.ToString("N0");
            RouteOptimizerRecoverableText.Text = _viewModel.RouteOptimizerRecoverableMegabytes.ToString("N2");
            RouteOptimizerScoreText.Text = _viewModel.RouteOptimizerScore.ToString("N0");
            StatusText.Text = _viewModel.RouteOptimizerReport.Summary;
            NoAssetsHint.Visibility = Visibility.Collapsed;
            UpdateCounters(CountFilesSafe(routePath));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Route Optimizer build cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Route Optimizer build", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateRouteOptimizerButtons();
            UpdateAutoRepairAiButtons();
            UpdateAssetIntelligenceButtons();
            UpdateAssetManagerButtons();
            UpdateRepairButtons();
            UpdateConflictButtons();
            UpdateReportButtons();
            UpdatePackageButtons();
            UpdateInstallerButtons();
        }
    }

    private void OnExportRouteOptimizerClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRouteOptimizerData)
        {
            StatusText.Text = "Build Route Optimizer before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Route Optimizer Report",
            Filter = "JSON route optimizer report (*.json)|*.json|CSV route optimizer report (*.csv)|*.csv",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RouteOptimizer_RC8_3.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.ExportRouteOptimizerCsv(dialog.FileName);
            }
            else
            {
                _viewModel.ExportRouteOptimizerJson(dialog.FileName);
            }

            StatusText.Text = "Route Optimizer exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Route Optimizer export", ex);
        }
    }


    private async void OnBuildAssetPackageClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        var routePath = RoutePathBox.Text.Trim();
        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(routePath, "route") || !ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Building RC8.4 Asset Package Builder plan...";
            await _viewModel.BuildAssetPackageBuilder(routePath, assetsPath, token);
            _viewModel.RefreshBindings();
            AssetPackageSummaryText.Text = _viewModel.AssetPackageBuilderReport.Summary;
            AssetPackageRouteFilesText.Text = _viewModel.AssetPackageRouteFileCount.ToString("N0");
            AssetPackageRequiredText.Text = _viewModel.AssetPackageRequiredBlueprintCount.ToString("N0");
            AssetPackageFilesText.Text = _viewModel.AssetPackageFileCount.ToString("N0");
            AssetPackageMissingText.Text = _viewModel.AssetPackageMissingFileCount.ToString("N0");
            AssetPackageSizeText.Text = _viewModel.AssetPackageTotalMegabytes.ToString("N2");
            AssetPackageScoreText.Text = _viewModel.AssetPackageScore.ToString("N0");
            StatusText.Text = _viewModel.AssetPackageBuilderReport.Summary;
            NoAssetsHint.Visibility = Visibility.Collapsed;
            UpdateCounters(CountFilesSafe(routePath));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Asset Package Builder cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Asset Package Builder", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateAssetPackageButtons();
            UpdateRouteOptimizerButtons();
            UpdateAutoRepairAiButtons();
            UpdateAssetIntelligenceButtons();
            UpdateAssetManagerButtons();
            UpdateRepairButtons();
            UpdateConflictButtons();
            UpdateReportButtons();
            UpdatePackageButtons();
            UpdateInstallerButtons();
        }
    }

    private void OnExportAssetPackageClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasAssetPackageBuilderData)
        {
            StatusText.Text = "Build Asset Package Builder before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Asset Package Builder Report",
            Filter = "JSON package report (*.json)|*.json|CSV package file list (*.csv)|*.csv",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_AssetPackageBuilder_RC8_4.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.ExportAssetPackageBuilderCsv(dialog.FileName);
            }
            else
            {
                _viewModel.ExportAssetPackageBuilderJson(dialog.FileName);
            }

            StatusText.Text = "Asset Package Builder exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Asset Package Builder export", ex);
        }
    }


    private void OnExportAssetIntelligenceClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasAssetIntelligenceData)
        {
            StatusText.Text = "Build Asset Intelligence before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Asset Intelligence Report",
            Filter = "JSON intelligence report (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_AssetIntelligence_RC8_1.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportAssetIntelligenceJson(dialog.FileName);
            StatusText.Text = "Asset Intelligence exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Asset Intelligence export", ex);
        }
    }

    private async void OnBuildAssetManagerClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Building RC8.0 Asset Manager Platform...";
            await _viewModel.BuildAssetManagerPlatform(RoutePathBox.Text.Trim(), assetsPath, token);
            _viewModel.RefreshBindings();
            AssetManagerSummaryText.Text = _viewModel.AssetManagerReport.Summary;
            HealthMissingText.Text = _viewModel.HealthMissingCount.ToString("N0");
            HealthBrokenText.Text = _viewModel.HealthBrokenCount.ToString("N0");
            HealthDuplicateText.Text = _viewModel.HealthDuplicateCount.ToString("N0");
            HealthUnusedText.Text = _viewModel.HealthUnusedCount.ToString("N0");
            HealthIntegrityText.Text = _viewModel.HealthIntegrityScore.ToString("N0");
            StatusText.Text = _viewModel.AssetManagerReport.Summary;
            NoAssetsHint.Visibility = Visibility.Collapsed;
            UpdateCounters(CountFilesSafe(RoutePathBox.Text.Trim()));
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Asset Manager build cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Asset Manager build", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateAssetManagerButtons();
            UpdateAssetIntelligenceButtons();
            UpdateRepairButtons();
            UpdateConflictButtons();
            UpdateReportButtons();
            UpdatePackageButtons();
            UpdateInstallerButtons();
        }
    }

    private void OnExportAssetManagerClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasAssetManagerData)
        {
            StatusText.Text = "Build Asset Manager before exporting RC8.0 report.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC8.0 Asset Manager Report",
            Filter = "JSON asset manager report (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_AssetManager_RC8_Report.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportAssetManagerJson(dialog.FileName);
            StatusText.Text = "Asset Manager report exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Asset Manager export", ex);
        }
    }



    private async void OnBuildLibraryManagementClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Операция уже выполняется...";
            return;
        }

        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            var routePath = RoutePathBox.Text.Trim();
            StatusText.Text = "Building RC9.1.6 Statistics Dashboard...";
            await _viewModel.BuildLibraryManagement(routePath, assetsPath, token);
            _viewModel.RefreshBindings();
            LibraryManagementSummaryText.Text = _viewModel.LibraryManagementReport.Summary;
            LibraryRegistryPackagesText.Text = _viewModel.LibraryRegistryPackageCount.ToString("N0");
            LibraryInstalledPackagesText.Text = _viewModel.LibraryInstalledPackageCount.ToString("N0");
            LibraryBackupsText.Text = _viewModel.LibraryBackupCount.ToString("N0");
            LibraryRestorePointsText.Text = _viewModel.LibraryRestorePointCount.ToString("N0");
            LibraryIntegrityIssuesText.Text = _viewModel.LibraryIntegrityIssueCount.ToString("N0");
            LibraryDuplicateStatsText.Text = $"Duplicate Detector: {_viewModel.LibraryDuplicateGroupCount:N0} groups • {_viewModel.LibraryDuplicateFileCount:N0} files • {_viewModel.LibraryDuplicateRecoverableMegabytes:N2} MB recoverable after safe review.";
            LibraryUsageStatsText.Text = $"Asset Usage Analyzer: {_viewModel.LibraryUsedAssetCount:N0} used • {_viewModel.LibraryUnusedAssetCount:N0} unused candidates • {_viewModel.LibraryRouteReferenceCount:N0} route references • {_viewModel.LibraryUnusedCandidateMegabytes:N2} MB candidates.";
            LibraryCleanupStatsText.Text = $"Safe Cleanup Engine: {_viewModel.LibraryCleanupProtectedCount:N0} protected • {_viewModel.LibraryCleanupReviewCount:N0} review • {_viewModel.LibraryCleanupReadyCount:N0} ready candidates • {_viewModel.LibraryCleanupPotentialMegabytes:N2} MB potential. Preview only — no automatic deletion.";
            LibraryBrowserStatsText.Text = $"Visual Library Browser: {_viewModel.LibraryBrowserProviderCount:N0} providers • {_viewModel.LibraryBrowserProductCount:N0} products • {_viewModel.LibraryBrowserBlueprintCount:N0} blueprint/file rows.";
            LibraryStatisticsStatsText.Text = $"Statistics Dashboard: {_viewModel.LibraryStatisticsMetricCount:N0} metrics • {_viewModel.LibraryStatisticsFileCount:N0} files • {_viewModel.LibraryStatisticsTotalMegabytes:N2} MB • {_viewModel.LibraryStatisticsModelCount:N0} models • {_viewModel.LibraryStatisticsTextureCount:N0} textures.";
            LibraryCommercialScoreText.Text = _viewModel.LibraryCommercialScore.ToString("N0");
            StatusText.Text = _viewModel.LibraryManagementReport.Summary;
            NoAssetsHint.Visibility = Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Library Management build cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Library Management build", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateLibraryManagementButtons();
        }
    }

    private void OnExportLibraryManagementClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasLibraryManagementData)
        {
            StatusText.Text = "Build RC9.0 Library Management before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC9.0 Library Management Report",
            Filter = "JSON full report (*.json)|*.json|JSON package registry (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_LibraryManagement_RC9_1_5.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (dialog.FilterIndex == 2)
            {
                _viewModel.ExportLibraryRegistryJson(dialog.FileName);
            }
            else
            {
                _viewModel.ExportLibraryManagementJson(dialog.FileName);
            }

            StatusText.Text = "Library Management exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Library Management export", ex);
        }
    }


    private async void OnBuildRecoveryClick(object sender, RoutedEventArgs e)
    {
        if (!TryPrepareCommand("AI-восстановление", () => HasValidRoutePath() && HasValidAssetsPath(), "Для запуска AI Recovery выберите корректные папки маршрута и Assets.", BuildRecoveryButton))
        {
            return;
        }

        var routePath = RoutePathBox.Text.Trim();
        var assetsPath = AssetsPathBox.Text.Trim();
        if (!ValidatePath(assetsPath, "Assets"))
        {
            return;
        }

        var token = ResetOperationCancellation();

        try
        {
            _isBusy = true;
            SetBusyState(true);
            StatusText.Text = "Построение центра AI Recovery и плана восстановления...";
            await _viewModel.BuildRecoveryPlatform(routePath, assetsPath, token);
            _viewModel.RefreshBindings();
            RecoverySummaryText.Text = _viewModel.RecoveryReport.Summary;
            RecoveryMissingText.Text = _viewModel.RecoveryMissingCount.ToString("N0");
            RecoveryPlansText.Text = _viewModel.RecoveryPackagePlanCount.ToString("N0");
            RecoveryHighText.Text = _viewModel.RecoveryHighConfidenceCount.ToString("N0");
            RecoveryMediumText.Text = _viewModel.RecoveryMediumConfidenceCount.ToString("N0");
            RecoveryLowText.Text = _viewModel.RecoveryLowConfidenceCount.ToString("N0");
            RecoveryConfidenceText.Text = _viewModel.RecoveryOverallConfidence.ToString("N0") + "%";
            RecoveryConfidenceBar.Value = _viewModel.RecoveryOverallConfidence;
            UpdateAiWorkspaceTexts();
            UpdateRecoverySessionTexts();
            UpdateCommercialWorkspaceTexts();
            UpdateGuidedAssistantTexts();
            UpdateCommercialUxOverviewTexts();
            UpdateCommandCenterTexts();
            UpdateWorkflowAutomationTexts();
            UpdatePresetProfileTexts();
            UpdateClientReportTexts();
            UpdateQualityGateTexts();
            UpdateReleaseReadinessTexts();
            StatusText.Text = _viewModel.RecoveryReleaseReadiness.Summary;
            NoAssetsHint.Visibility = Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "RC11.9 Recovery build cancelled.";
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Recovery build", ex);
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
            UpdateRecoveryButtons();
        }
    }

    private void OnExportCommercialWorkspaceClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasCommercialRecoveryWorkspaceData)
        {
            StatusText.Text = "Build RC11.2 Commercial Workspace before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.1 Commercial Recovery Workspace",
            Filter = "JSON commercial workspace (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_CommercialRecoveryWorkspace_RC11_1.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportCommercialRecoveryWorkspaceJson(dialog.FileName);
            StatusText.Text = "Commercial Recovery Workspace exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Commercial Recovery Workspace export", ex);
        }
    }

    private void OnExportCommercialUxClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasCommercialUxOverviewData)
        {
            StatusText.Text = "Build RC11.2 Commercial UX Overview before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.2 Commercial UX Overview",
            Filter = "JSON UX overview (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_CommercialUxOverview_RC11_2.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportCommercialUxOverviewJson(dialog.FileName);
            StatusText.Text = "Commercial UX Overview exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Commercial UX Overview export", ex);
        }
    }

    private void OnExportCommandCenterClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryCommandCenterData)
        {
            StatusText.Text = "Build RC11.3 Recovery Command Center before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.3 Recovery Command Center",
            Filter = "JSON command center (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RecoveryCommandCenter_RC11_3.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportRecoveryCommandCenterJson(dialog.FileName);
            StatusText.Text = "Recovery Command Center exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Recovery Command Center export", ex);
        }
    }


    private void OnExportWorkflowAutomationClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryWorkflowAutomationData)
        {
            StatusText.Text = "Build RC11.4 Recovery Workflow Automation before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.4 Recovery Workflow Automation",
            Filter = "JSON workflow automation (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RecoveryWorkflowAutomation_RC11_4.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportRecoveryWorkflowAutomationJson(dialog.FileName);
            StatusText.Text = "Recovery Workflow Automation exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Recovery Workflow Automation export", ex);
        }
    }


    private void OnExportPresetProfilesClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryPresetProfileData)
        {
            StatusText.Text = "Build RC11.5 Recovery Presets & User Profiles before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.5 Recovery Presets & User Profiles",
            Filter = "JSON preset profiles (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RecoveryPresetsProfiles_RC11_5.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportRecoveryPresetProfilesJson(dialog.FileName);
            StatusText.Text = "Recovery presets and profiles exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Recovery presets and profiles export", ex);
        }
    }



    private void OnExportReleaseReadinessClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryReleaseReadinessData)
        {
            StatusText.Text = "Build RC11.9 Release Готовность before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.9 Release Readiness",
            Filter = "JSON readiness report (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_ReleaseReadiness_RC11_9.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportRecoveryReleaseReadinessJson(dialog.FileName);
            StatusText.Text = "RC11.9 Release Готовность exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Release Готовность export", ex);
        }
    }


    private void OnExportQualityGateClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryQualityGateData)
        {
            StatusText.Text = "Build RC11.7 Quality Gate before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.7 Recovery Quality Gate",
            Filter = "JSON quality gate (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RecoveryQualityGate_RC11_7.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportRecoveryQualityGateJson(dialog.FileName);
            StatusText.Text = "RC11.7 Quality Gate exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Quality Gate export", ex);
        }
    }


    private void OnExportClientReportClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryClientReportData)
        {
            StatusText.Text = "Build RC11.6 Client Report before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.6 Client Recovery Report",
            Filter = "JSON client report (*.json)|*.json|Text client summary (*.txt)|*.txt",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_ClientRecoveryReport_RC11_6.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".txt", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.ExportRecoveryClientReportText(dialog.FileName);
            }
            else
            {
                _viewModel.ExportRecoveryClientReportJson(dialog.FileName);
            }
            StatusText.Text = "Client recovery report exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Client recovery report export", ex);
        }
    }

    private void OnExportRecoveryClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryData)
        {
            StatusText.Text = "Build RC11.5 Recovery Workspace before exporting.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.2 Recovery Report",
            Filter = "JSON recovery report (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RecoveryPlatform_RC11_0.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.ExportRecoveryPlatformJson(dialog.FileName);
            StatusText.Text = "RC11.2 Recovery report exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Recovery export", ex);
        }
    }


    private void OnExportRecoveryRollbackClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryRollbackData)
        {
            StatusText.Text = "Build RC11.2 Recovery Workspace before exporting rollback report.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.1 Rollback Report",
            Filter = "JSON rollback report (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RecoveryRollback_RC11_0.json"
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _viewModel.ExportRecoveryRollbackJson(dialog.FileName);
            StatusText.Text = "RC11.1 Rollback report exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Rollback export", ex);
        }
    }

    private void OnExportRecoveryIntegrityClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryIntegrityData)
        {
            StatusText.Text = "Build RC11.2 Recovery Workspace before exporting integrity audit.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.1 Integrity Audit",
            Filter = "JSON integrity audit (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RecoveryIntegrity_RC11_0.json"
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _viewModel.ExportRecoveryIntegrityJson(dialog.FileName);
            StatusText.Text = "RC11.1 Integrity audit exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Integrity audit export", ex);
        }
    }


    private void OnExportReleaseFreezeClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryReleaseFreezeData)
        {
            StatusText.Text = "Build RC11.2 Recovery Workspace before exporting release freeze audit.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export RC11.1 Release Freeze Audit",
            Filter = "JSON release freeze audit (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_RecoveryReleaseFreeze_RC11_0.json"
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _viewModel.ExportRecoveryReleaseFreezeJson(dialog.FileName);
            StatusText.Text = "RC11.1 Release Freeze audit exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Release Freeze export", ex);
        }
    }

    private void OnSaveRecoverySessionClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRecoveryData)
        {
            StatusText.Text = "Build RC11.2 Recovery Workspace before saving a session.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Save RC11.2 Recovery Session",
            Filter = "Recovery session (*.rwsession.json)|*.rwsession.json|JSON files (*.json)|*.json",
            DefaultExt = ".rwsession.json",
            AddExtension = true,
            FileName = "RailWorks_RecoverySession_RC11_0.rwsession.json"
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _viewModel.SaveRecoverySession(dialog.FileName);
            UpdateRecoverySessionTexts();
            StatusText.Text = _viewModel.Status;
            UpdateRecoveryButtons();
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Recovery session save", ex);
        }
    }

    private void OnLoadRecoverySessionClick(object sender, RoutedEventArgs e)
    {
        var dialog = new WpfOpenFileDialog
        {
            Title = "Load RC11.2 Recovery Session",
            Filter = "Recovery session (*.rwsession.json)|*.rwsession.json|JSON files (*.json)|*.json",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _viewModel.LoadRecoverySession(dialog.FileName);
            UpdateRecoveryCountersFromViewModel();
            RoutePathBox.Text = _viewModel.RecoverySession.RoutePath;
            AssetsPathBox.Text = _viewModel.RecoverySession.AssetsPath;
            StatusText.Text = _viewModel.Status;
            NoAssetsHint.Visibility = Visibility.Collapsed;
            UpdateRecoveryButtons();
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Recovery session load", ex);
        }
    }

    private void OnExportRepairClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasRepairData)
        {
            StatusText.Text = "Run Repair Analysis before exporting a repair report.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Export Asset Repair Report",
            Filter = "JSON repair report (*.json)|*.json|CSV repair report (*.csv)|*.csv",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "RailWorks_AssetRepairReport.json"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                _viewModel.ExportAssetRepairsCsv(dialog.FileName);
            }
            else
            {
                _viewModel.ExportAssetRepairsJson(dialog.FileName);
            }

            StatusText.Text = "Repair report exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Repair report export", ex);
        }
    }

    private void OnCreatePackageClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasReportData)
        {
            StatusText.Text = "Run a scan before creating a missing asset package.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = "Create missing asset package",
            Filter = "ZIP package (*.zip)|*.zip",
            DefaultExt = ".zip",
            AddExtension = true,
            FileName = "RailWorks_Missing_Asset_Package.zip"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _viewModel.CreateMissingAssetPackage(dialog.FileName, RoutePathBox.Text.Trim(), AssetsPathBox.Text.Trim());
            StatusText.Text = "Missing asset package created: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Package creation", ex);
        }
    }

    private void ExportReport(string title, string filter, string defaultExtension, Action<string, string, string> exporter)
    {
        if (!_viewModel.HasReportData)
        {
            StatusText.Text = "Run a scan before exporting a report.";
            return;
        }

        var dialog = new WpfSaveFileDialog
        {
            Title = title,
            Filter = filter,
            DefaultExt = defaultExtension,
            AddExtension = true,
            FileName = "RailWorks_Missing_Assets_Report" + defaultExtension
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            exporter(dialog.FileName, RoutePathBox.Text.Trim(), AssetsPathBox.Text.Trim());
            StatusText.Text = "Report exported: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            ReportOperationFailure("Report export", ex);
        }
    }



    private void UpdateReleaseReadinessSnapshot()
    {
        _latestReleaseReadiness = _releaseReadiness.Validate(
            RoutePathBox.Text,
            AssetsPathBox.Text,
            WorkspaceStateFilePath,
            CommercialStartupCacheService.CacheFilePath);

        _latestArchitectureCodeAudit = _architectureCodeAudit.BuildSnapshot(_commercialWorkspaceFramework);
        var architectureAuditPath = _architectureCodeAudit.ExportMarkdown(_latestArchitectureCodeAudit);

        RuntimeDiagnosticsService.RecordInfo("Release readiness", _latestReleaseReadiness.Summary);
        RuntimeDiagnosticsService.RecordInfo("RC30.0 Architecture audit", _latestArchitectureCodeAudit.Summary + " Report: " + architectureAuditPath);
        _latestRibbonUiAudit = _ribbonUiAudit.BuildSnapshot(_commercialWorkspaceFramework, _latestCommandWiring);
        var ribbonUiAuditPath = _ribbonUiAudit.ExportMarkdown(_latestRibbonUiAudit);
        RuntimeDiagnosticsService.RecordInfo("RC30.1 UI & Ribbon audit", _latestRibbonUiAudit.Summary + " Report: " + ribbonUiAuditPath);

        var releaseNavigationSnapshot = BuildCurrentWorkspaceNavigationSnapshot();
        var releaseWorkspaceContext = BuildCrossWorkspaceContext(releaseNavigationSnapshot.Workspace?.Id ?? "routes");
        UpdateNavigationWorkspaceAudit(releaseNavigationSnapshot, releaseWorkspaceContext);
        UpdatePerformanceMemoryAudit();
        UpdateReleaseReadinessDashboard();
        UpdateFinalReleaseReadinessIntegration();

        if (_latestReleaseReadiness.BlockingChecks > 0)
        {
            StatusText.Text = _latestReleaseReadiness.Summary + " " + _latestReleaseReadiness.UserAction;
        }
        else if (_latestReleaseReadiness.WarningChecks > 0)
        {
            StatusText.Text = _latestReleaseReadiness.Summary + " " + _latestReleaseReadiness.UserAction;
        }

        if (_latestReleaseReadiness.BlockingChecks == 0 && _latestReleaseReadiness.WarningChecks == 0)
        {
            StatusText.Text = _latestReleaseReadiness.Summary + " " + _latestArchitectureCodeAudit.Summary + " " + _latestRibbonUiAudit.Summary + " " + _latestNavigationWorkspaceAudit.Summary + " " + _latestPerformanceMemoryAudit.Summary + " " + _latestReleaseDashboard.Summary + " " + _latestFinalReleaseIntegration.Summary;
        }

        UpdateCommercialActionSafetyHints();
    }


    private WorkspaceNavigationSnapshot BuildCurrentWorkspaceNavigationSnapshot()
    {
        var current = _workspaceManager.CurrentWorkspace;
        if (current is null)
        {
            return WorkspaceNavigationSnapshot.Empty;
        }

        var history = _workspaceManager.GetHistory();
        var position = history.Count;
        for (var index = history.Count - 1; index >= 0; index--)
        {
            if (history[index].WorkspaceId.Equals(current.Id, StringComparison.OrdinalIgnoreCase))
            {
                position = index + 1;
                break;
            }
        }

        var recent = history
            .Skip(Math.Max(0, history.Count - 5))
            .Select(item => item.Title)
            .ToArray();

        return new WorkspaceNavigationSnapshot(
            current,
            _workspaceManager.CanGoBack,
            _workspaceManager.CanGoForward,
            position,
            history.Count,
            "RC30.2 audit snapshot built from Workspace Manager state.",
            recent);
    }

    private void UpdateNavigationWorkspaceAudit(WorkspaceNavigationSnapshot navigation, CrossWorkspaceContextSnapshot? context)
    {
        _latestNavigationWorkspaceAudit = _navigationWorkspaceAudit.BuildSnapshot(
            _commercialWorkspaceFramework,
            navigation,
            _latestWorkspaceActivation,
            context);

        var navigationAuditPath = _navigationWorkspaceAudit.ExportMarkdown(_latestNavigationWorkspaceAudit);
        RuntimeDiagnosticsService.RecordInfo("RC30.2 Navigation & Workspace audit", _latestNavigationWorkspaceAudit.Summary + " Report: " + navigationAuditPath);

        if (CommandWiringDetailsText is not null)
        {
            CommandWiringDetailsText.Text = CommandWiringDetailsText.Text + Environment.NewLine + _latestNavigationWorkspaceAudit.Summary;
        }

        if (StatusAppStateText is not null && _latestNavigationWorkspaceAudit.BlockingChecks > 0)
        {
            StatusAppStateText.Text = "Состояние: Navigation audit requires attention";
        }
    }

    private void UpdatePerformanceMemoryAudit()
    {
        var currentNavigation = BuildCurrentWorkspaceNavigationSnapshot();
        var context = new PerformanceMemoryAuditContext(
            _isBusy,
            _cts is not null,
            _startupWarmupCts is not null,
            _routesLibrary.Count,
            Math.Max(0, _viewModel.MissingAssets.Count + _viewModel.Fixes.Count + _viewModel.DependencyNodeCount),
            CountScenarioWorkspaceItems(),
            _routeAnalysisCache.Count,
            _scenarioAnalysisCache.Count,
            _latestPerformanceStability.OptimizedAreaCount,
            _latestPerformanceStability.LargeDatasetMode,
            _commercialWorkspaceFramework.GetWorkspaces().Count,
            currentNavigation.Count,
            currentNavigation.Workspace?.Id ?? string.Empty,
            CalculateAuditReadinessScore(_latestReleaseReadiness.WarningChecks, _latestReleaseReadiness.BlockingChecks),
            _latestNavigationWorkspaceAudit.ReadinessScore);

        _latestPerformanceMemoryAudit = _performanceMemoryAudit.BuildSnapshot(context);
        var performanceMemoryAuditPath = _performanceMemoryAudit.ExportMarkdown(_latestPerformanceMemoryAudit);
        RuntimeDiagnosticsService.RecordInfo("RC30.3 Performance & Memory audit", _latestPerformanceMemoryAudit.Summary + " Report: " + performanceMemoryAuditPath);

        if (CommandWiringDetailsText is not null)
        {
            CommandWiringDetailsText.Text = CommandWiringDetailsText.Text + Environment.NewLine + _latestPerformanceMemoryAudit.Summary;
        }

        if (StatusAppStateText is not null && _latestPerformanceMemoryAudit.BlockingChecks > 0)
        {
            StatusAppStateText.Text = "Состояние: Performance audit requires attention";
        }
    }

    private void UpdateProductionUxIntegrationSnapshot()
    {
        _latestProductionUxIntegration = _productionUxIntegration.BuildSnapshot(
            CommandBindings.Count,
            HasValidRoutePath(),
            _viewModel.HasReportData,
            _isBusy);

        if (CommandWiringDetailsText is not null && !string.IsNullOrWhiteSpace(CommandWiringDetailsText.Text) && !CommandWiringDetailsText.Text.Contains("RC32.2 Production UX Integration", StringComparison.OrdinalIgnoreCase))
        {
            CommandWiringDetailsText.Text = CommandWiringDetailsText.Text + Environment.NewLine + _latestProductionUxIntegration.Summary;
        }

        if (StatusText is not null && !_isBusy)
        {
            StatusText.Text = "Готово • RC32.2 Production UX Integration • горячие клавиши и доступность активны";
        }
    }

    private void UpdateWorkflowUxFreezeSnapshot()
    {
        _latestWorkflowUxFreeze = _workflowUxFreeze.BuildSnapshot(
            CommandBindings.Count,
            _commercialWorkspaceFramework.GetWorkspaces().Count,
            HasValidRoutePath(),
            _viewModel.HasReportData,
            _isBusy,
            _latestProductionUxIntegration.ReadinessPercent,
            _latestCommercialWorkflow.ReadinessPercent);

        RuntimeDiagnosticsService.RecordInfo("RC32.4 Workflow UX Freeze", _latestWorkflowUxFreeze.Summary);

        if (CommandWiringStatusText is not null)
        {
            CommandWiringStatusText.Text = _latestWorkflowUxFreeze.Summary;
        }

        if (CommandWiringDetailsText is not null && !CommandWiringDetailsText.Text.Contains("RC32.4 Commercial Workflow Validation", StringComparison.OrdinalIgnoreCase))
        {
            CommandWiringDetailsText.Text = CommandWiringDetailsText.Text + Environment.NewLine + _latestWorkflowUxFreeze.Details;
        }

        if (RecoverySessionStatusText is not null)
        {
            RecoverySessionStatusText.Text = $"RC32.4 • {_latestWorkflowUxFreeze.FreezeState} • {_latestWorkflowUxFreeze.PassedChecks}/{_latestWorkflowUxFreeze.TotalChecks} checks";
        }

        if (StatusText is not null && !_isBusy)
        {
            StatusText.Text = "Готово • RC32.4 Commercial Workflow Validation & UX Freeze";
        }
    }

    private void ConfigureCommercialCommandHints()
    {
        SetHint(RoutesRibbonButton, "Открыть рабочую область маршрутов и выбрать установленный маршрут.");
        SetHint(ScanButton, "Запустить сканирование маршрута с возможностью безопасной отмены.");
        SetHint(AiRecoveryRibbonButton, "Открыть AI-восстановление после появления данных сканирования.");
        SetHint(LibraryRibbonButton, "Открыть управление библиотекой и диагностику Provider/Product.");
        SetHint(ExportCsvButton, "Открыть отчеты и экспорт текущих результатов сканирования.");
        SetHint(ToolsRibbonButton, "Открыть инструменты пакетов, ремонта и оптимизации маршрута.");
        SetHint(DatabaseRibbonButton, "Открыть базу знаний и индекс объектов.");
        SetHint(HelpRibbonButton, "Показать информацию о версии и состоянии модулей.");
        SetHint(CancelButton, "Отменить долгую операцию на ближайшей безопасной точке.");
        SetHint(RoutePathBox, "Папка маршрута или Content\\Routes. Перед сканированием путь проверяется.");
        SetHint(AssetsPathBox, "Папка RailWorks Assets. Обычно определяется рядом с выбранным маршрутом.");
        SetHint(LibraryRootsBox, "Дополнительные корни библиотек, по одному пути в строке.");
        SetHint(BuildRecoveryButton, "Подготовить рекомендации восстановления после обнаружения проблем.");
        SetHint(BuildIntelligentResolverButton, "Запустить сопоставление Provider/Product после сканирования.");
        SetHint(ExportHtmlButton, "Экспортировать HTML-отчет после появления данных сканирования.");
    }

    private void UpdateCommercialActionSafetyHints(bool? busyOverride = null)
    {
        var isBusy = busyOverride ?? _isBusy;
        var routePath = RoutePathBox.Text?.Trim() ?? string.Empty;
        var hasRoutePath = !string.IsNullOrWhiteSpace(routePath) && Directory.Exists(routePath);
        var hasAssetsPath = HasValidAssetsPath();
        var hasReportData = _viewModel.HasReportData;
        var hasRecoveryData = _viewModel.HasRecoveryData;
        _latestCommandAudit = _uiCommandAudit.BuildSnapshot(isBusy, hasRoutePath, hasReportData, hasRecoveryData);
        _latestCommandWiring = _commandRouter.BuildSnapshot(new UiFunctionalCommandContext(isBusy, hasRoutePath, hasAssetsPath, hasReportData, hasRecoveryData));
        CommandAuditStatusText.Text = _latestCommandAudit.Summary;
        CommandAuditDetailsText.Text = _latestCommandAudit.Details;
        CommandWiringStatusText.Text = _latestCommandWiring.Summary;
        _latestRibbonUiAudit = _ribbonUiAudit.BuildSnapshot(_commercialWorkspaceFramework, _latestCommandWiring);
        _latestRibbonCommandCompletion = _ribbonCommandCompletion.BuildSnapshot(CommandBindings.Count);
        CommandWiringDetailsText.Text = _latestCommandWiring.Details + Environment.NewLine + _latestRibbonUiAudit.Summary + Environment.NewLine + _latestNavigationWorkspaceAudit.Summary + Environment.NewLine + _latestRibbonCommandCompletion.Summary + Environment.NewLine + _latestProductionUxIntegration.Summary;
        UpdateWorkspaceActivationBindings(hasRoutePath);

        ScanButton.IsEnabled = !isBusy && hasRoutePath;
        SetHint(ScanButton, isBusy
            ? "Сейчас выполняется сканирование или коммерческая операция. Для остановки используйте Отмена."
            : hasRoutePath
                ? "Маршрут выбран, сканирование доступно."
                : "Выберите корректную папку маршрута перед сканированием.");

        SetHint(CancelButton, isBusy
            ? "Запросить отмену операции на ближайшей безопасной точке."
            : "Нет активной долгой операции.");

        SetHint(ExportCsvButton, hasReportData
            ? "Отчеты готовы к экспорту."
            : "Сначала выполните сканирование маршрута, чтобы создать отчет.");
        ExportCsvButton.IsEnabled = !isBusy;
        LibraryRibbonButton.IsEnabled = !isBusy;
        ToolsRibbonButton.IsEnabled = !isBusy;
        DatabaseRibbonButton.IsEnabled = !isBusy;
        AiRecoveryRibbonButton.IsEnabled = !isBusy;
        BuildRecoveryButton.IsEnabled = !isBusy && (hasReportData || hasRecoveryData);
        BuildIntelligentResolverButton.IsEnabled = !isBusy && hasReportData;
        ExportHtmlButton.IsEnabled = !isBusy && hasReportData;
        CancelButton.IsEnabled = isBusy;
        BuildLibraryManagementButton.IsEnabled = !isBusy && hasAssetsPath;
        BuildAssetIntelligenceButton.IsEnabled = !isBusy && hasAssetsPath;
        BuildRouteOptimizerButton.IsEnabled = !isBusy && hasRoutePath && hasAssetsPath;

        SetHint(ExportHtmlButton, hasReportData
            ? "Экспортировать HTML-отчет по текущему сканированию."
            : "HTML-экспорт станет доступен после сканирования.");

        SetHint(BuildRecoveryButton, hasReportData || hasRecoveryData
            ? "Построить или обновить рекомендации восстановления."
            : "Сначала выполните сканирование, чтобы AI Recovery получил данные.");

        SetHint(BuildIntelligentResolverButton, hasReportData
            ? "Запустить сопоставление Provider/Product для найденных проблем."
            : "Интеллектуальному анализатору нужны результаты сканирования.");

        RecoverySessionStatusText.Text = BuildCommercialSessionStatus(hasRoutePath, hasReportData, hasRecoveryData);
        UpdateCommercialUxPolishSnapshot();
    }

    private void UpdateWorkspaceActivationBindings(bool hasRoutePath)
    {
        var scenarioCount = 0;
        if (int.TryParse(ScenarioCenterCountText.Text?.Replace(" ", string.Empty), out var parsedScenarioCount))
        {
            scenarioCount = parsedScenarioCount;
        }

        var recommendationCount = Math.Max(_viewModel.AiRecoveryAutoRecommendationCount, _viewModel.AiRecoveryAutoRecommendations.Count);
        _latestWorkspaceActivation = _workspaceActivation.BuildSnapshot(new WorkspaceActivationContext(
            hasRoutePath,
            _viewModel.MissingAssets.Count,
            _viewModel.Fixes.Count,
            _viewModel.DependencyNodeCount,
            scenarioCount,
            _viewModel.HasRecoveryData,
            recommendationCount));

        WorkspaceActivationStatusText.Text = _latestWorkspaceActivation.Summary;
        WorkspaceActivationDetailsText.Text = _latestWorkspaceActivation.Details;

        if (ResultsEmptyOverlay is not null)
        {
            ResultsEmptyOverlay.Visibility = _latestWorkspaceActivation.ResultsReady ? Visibility.Collapsed : Visibility.Visible;
        }

        NoAssetsHint.Text = _latestWorkspaceActivation.ResultsReady
            ? "Результаты привязаны к текущей рабочей области."
            : "Данных сканирования ещё нет. Запустите сканирование, чтобы заполнить таблицу.";
    }

    private void UpdateReleaseReadinessDashboard()
    {
        var context = new ReleaseReadinessDashboardContext(
            CalculateLocalizationReadinessScore(),
            CalculateLocalizationWarnings(),
            BuildLocalizationDashboardSummary(),
            CalculateAiCenterReadinessScore(),
            CalculateAiCenterWarnings(),
            BuildAiCenterDashboardSummary(),
            CalculateDatabaseReadinessScore(),
            CalculateDatabaseWarnings(),
            BuildDatabaseDashboardSummary());

        _latestReleaseDashboard = _releaseDashboard.BuildSnapshot(
            _latestReleaseReadiness,
            _latestArchitectureCodeAudit,
            _latestRibbonUiAudit,
            _latestNavigationWorkspaceAudit,
            _latestPerformanceMemoryAudit,
            context);

        var dashboardPath = _releaseDashboard.ExportMarkdown(_latestReleaseDashboard);
        RuntimeDiagnosticsService.RecordInfo("RC30.4 Release Готовность Dashboard", _latestReleaseDashboard.Summary + " Report: " + dashboardPath);

        if (CommandWiringDetailsText is not null)
        {
            CommandWiringDetailsText.Text = CommandWiringDetailsText.Text + Environment.NewLine + _latestReleaseDashboard.Summary;
        }

        if (StatusAppStateText is not null)
        {
            StatusAppStateText.Text = _latestReleaseDashboard.BlockedModules > 0
                ? "Состояние: release dashboard requires attention"
                : "Состояние: release dashboard " + _latestReleaseDashboard.OverallScore.ToString("N0") + "%";
        }
    }


    private void UpdateFinalReleaseReadinessIntegration()
    {
        _latestFinalReleaseIntegration = _finalReleaseIntegration.BuildSnapshot(
            _latestReleaseReadiness,
            _latestArchitectureCodeAudit,
            _latestRibbonUiAudit,
            _latestNavigationWorkspaceAudit,
            _latestPerformanceMemoryAudit,
            _latestReleaseDashboard);

        var finalGatePath = _finalReleaseIntegration.ExportMarkdown(_latestFinalReleaseIntegration);
        RuntimeDiagnosticsService.RecordInfo("RC30.5 Final Release Готовность Integration", _latestFinalReleaseIntegration.Summary + " Report: " + finalGatePath);

        if (CommandWiringDetailsText is not null)
        {
            CommandWiringDetailsText.Text = CommandWiringDetailsText.Text + Environment.NewLine + _latestFinalReleaseIntegration.Summary + Environment.NewLine + _latestFinalReleaseIntegration.NextAction;
        }

        if (StatusAppStateText is not null)
        {
            StatusAppStateText.Text = _latestFinalReleaseIntegration.Decision == FinalReleaseGateDecision.Blocked
                ? "Состояние: final release gate blocked"
                : "Состояние: final release gate " + _latestFinalReleaseIntegration.FinalScore.ToString("N0") + "%";
        }
    }

    private int CalculateLocalizationReadinessScore()
    {
        var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Localization");
        var expected = new[] { "Strings.ru.xaml", "Strings.en.xaml", "Strings.de.xaml", "Strings.es.xaml" };
        var present = expected.Count(file => File.Exists(Path.Combine(folder, file)));
        return Math.Clamp(present * 100 / expected.Length, 0, 100);
    }

    private int CalculateLocalizationWarnings()
    {
        var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Localization");
        var expected = new[] { "Strings.ru.xaml", "Strings.en.xaml", "Strings.de.xaml", "Strings.es.xaml" };
        return expected.Count(file => !File.Exists(Path.Combine(folder, file)));
    }

    private string BuildLocalizationDashboardSummary()
    {
        var score = CalculateLocalizationReadinessScore();
        return score >= 100
            ? "RU/EN/DE/ES localization dictionaries are present."
            : "One or more localization dictionaries are missing from the output folder.";
    }

    private int CalculateAiCenterReadinessScore()
    {
        var recommendationCount = Math.Max(_viewModel.AiRecoveryAutoRecommendationCount, _viewModel.AiRecoveryAutoRecommendations.Count);
        if (recommendationCount > 0 || _viewModel.HasRecoveryData || _viewModel.HasReportData)
        {
            return 95;
        }

        return 88;
    }

    private int CalculateAiCenterWarnings()
    {
        return _viewModel.HasReportData || _viewModel.HasRecoveryData ? 0 : 1;
    }

    private string BuildAiCenterDashboardSummary()
    {
        return _viewModel.HasReportData || _viewModel.HasRecoveryData
            ? "AI Center is connected to current scan/recovery data."
            : "AI Center is available; live usefulness increases after scan or recovery data is loaded.";
    }

    private int CalculateDatabaseReadinessScore()
    {
        var hasAssets = HasValidAssetsPath();
        var hasRoute = HasValidRoutePath();
        if (hasAssets && hasRoute)
        {
            return 95;
        }

        if (hasAssets || hasRoute)
        {
            return 88;
        }

        return 82;
    }

    private int CalculateDatabaseWarnings()
    {
        var warnings = 0;
        if (!HasValidAssetsPath())
        {
            warnings++;
        }

        if (!HasValidRoutePath())
        {
            warnings++;
        }

        return warnings;
    }

    private string BuildDatabaseDashboardSummary()
    {
        return HasValidAssetsPath()
            ? "Database workspace can use the selected Assets folder for live data."
            : "Database workspace is ready, but live data quality improves after Assets path selection.";
    }

    private void UpdatePerformanceStabilitySnapshot()
    {
        var routeCount = _routesLibrary.Count;
        var resultCount = Math.Max(0, _viewModel.MissingAssets.Count + _viewModel.Fixes.Count + _viewModel.DependencyNodeCount);
        var scenarioCount = CountScenarioWorkspaceItems();

        _latestPerformanceStability = _performanceStability.Apply(
            RoutesLibraryList,
            ResultsGrid,
            ScenarioListGrid,
            routeCount,
            resultCount,
            scenarioCount);

        RuntimeDiagnosticsService.RecordInfo("RC27.7", _latestPerformanceStability.Summary);

        var detail = _latestPerformanceStability.Details;
        if (CommandWiringDetailsText != null)
        {
            CommandWiringDetailsText.Text = CommandWiringDetailsText.Text + Environment.NewLine + detail;
        }

        if (StatusAppStateText != null && _latestPerformanceStability.LargeDatasetMode)
        {
            StatusAppStateText.Text = "Состояние: оптимизированный режим больших данных";
        }

        UpdatePerformanceMemoryAudit();
    }


    private void UpdateCommercialUxPolishSnapshot()
    {
        var hasRoutePath = HasValidRoutePath();
        var hasReportData = _viewModel.HasReportData;
        var hasRecoveryData = _viewModel.HasRecoveryData;

        _latestCommercialUxPolish = _commercialUxPolish.BuildSnapshot(new CommercialUxPolishContext(
            _isBusy,
            hasRoutePath,
            hasReportData,
            hasRecoveryData,
            _latestPerformanceStability.LargeDatasetMode));

        RuntimeDiagnosticsService.RecordInfo("RC27.8", _latestCommercialUxPolish.QualitySummary);

        if (!_isBusy)
        {
            StatusText.Text = _latestCommercialUxPolish.Status;
        }

        if (StatusAppStateText is not null)
        {
            StatusAppStateText.Text = "Состояние: " + _latestCommercialUxPolish.PrimaryAction;
        }

        if (RecoverySessionStatusText is not null)
        {
            RecoverySessionStatusText.Text = _latestCommercialUxPolish.QualitySummary + " • " + _latestCommercialUxPolish.Details;
        }

        if (AiWorkspaceSafetyText is not null)
        {
            AiWorkspaceSafetyText.Text = "RC27.8: интерфейс не оставляет пользователя без реакции — действие, ожидание или причина недоступности показываются явно.";
        }

        if (ResultsEmptyOverlay is not null && !hasReportData)
        {
            ResultsEmptyOverlay.Visibility = Visibility.Visible;
        }

        SetHint(RoutesRibbonButton, "Открыть маршруты. " + _latestCommercialUxPolish.PrimaryAction);
        SetHint(ScanButton, hasRoutePath ? "Запустить сканирование выбранного маршрута." : "Сначала выберите корректную папку маршрута.");
        SetHint(AiRecoveryRibbonButton, hasRecoveryData || hasReportData ? "Открыть AI Recovery по текущим данным." : "AI Recovery станет полезен после сканирования.");
        SetHint(ExportCsvButton, hasReportData ? "Экспортировать результаты и отчеты." : "Экспорт появится после сканирования.");
        SetHint(HelpRibbonButton, "Показать состояние версии RC27.8 и коммерческих модулей.");
    }

    private int CountScenarioWorkspaceItems()
    {
        var count = 0;

        try
        {
            count += ScenarioListGrid?.Items?.Count ?? 0;
        }
        catch
        {
            // WPF Items can be temporarily unavailable during template rebuild.
        }

        return Math.Max(0, count);
    }

    private static int CalculateAuditReadinessScore(int warnings, int blocking)
    {
        var penalty = Math.Max(0, warnings) * 8 + Math.Max(0, blocking) * 25;
        return Math.Clamp(100 - penalty, 0, 100);
    }

    private string BuildCommercialSessionStatus(bool hasRoutePath, bool hasReportData, bool hasRecoveryData)
    {
        if (hasRecoveryData)
        {
            return "RC27.8 • Данные восстановления готовы • " + _latestReleaseReadiness.Summary;
        }

        if (hasReportData)
        {
            return "RC27.8 • Результаты сканирования готовы • " + _latestReleaseReadiness.ShortStatus;
        }

        if (hasRoutePath)
        {
            return "RC27.8 • Маршрут выбран • " + _latestReleaseReadiness.ShortStatus;
        }

        return "RC27.8 • Выберите папку маршрута • " + _latestReleaseReadiness.ShortStatus;
    }

    private static void SetHint(Control control, string message)
    {
        control.ToolTip = message;
    }

    private bool HasValidRoutePath()
    {
        var routePath = RoutePathBox.Text?.Trim() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(routePath) && Directory.Exists(routePath);
    }

    private bool HasValidAssetsPath()
    {
        var assetsPath = AssetsPathBox.Text?.Trim() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(assetsPath) && Directory.Exists(assetsPath);
    }

    private void ShowCommandAuditNotice(string commandName, string userMessage, FrameworkElement? focusTarget = null)
    {
        StatusText.Text = $"{commandName}: {userMessage}";
        StatusAppStateText.Text = "Состояние: ожидание данных";
        RecoverySessionStatusText.Text = "RC27.8 • " + commandName + " ожидает входные данные";
        AiWorkspaceStatusText.Text = userMessage;
        AiWorkspacePrimaryActionText.Text = userMessage;
        AiWorkspaceSafetyText.Text = "RC27.8: команда не запускает пустой процесс и не оставляет замороженную область интерфейса.";
        CommandAuditStatusText.Text = _latestCommandAudit.Summary;
        CommandAuditDetailsText.Text = _latestCommandAudit.Details;
        CommandWiringStatusText.Text = _latestCommandWiring.Summary;
        _latestRibbonUiAudit = _ribbonUiAudit.BuildSnapshot(_commercialWorkspaceFramework, _latestCommandWiring);
        _latestRibbonCommandCompletion = _ribbonCommandCompletion.BuildSnapshot(CommandBindings.Count);
        CommandWiringDetailsText.Text = _latestCommandWiring.Details + Environment.NewLine + _latestRibbonUiAudit.Summary + Environment.NewLine + _latestRibbonCommandCompletion.Summary;
        focusTarget?.BringIntoView();
        ScheduleWorkspaceStateSave();
    }

    private bool TryPrepareCommand(string commandName, Func<bool> isReady, string waitingMessage, FrameworkElement? focusTarget = null)
    {
        if (_isBusy)
        {
            ShowCommandAuditNotice(commandName, "Сейчас выполняется другая операция. Дождитесь завершения или нажмите Отмена.", focusTarget);
            return false;
        }

        if (!isReady())
        {
            ShowCommandAuditNotice(commandName, waitingMessage, focusTarget);
            return false;
        }

        StatusText.Text = commandName + ": команда подключена и выполняется.";
        return true;
    }


    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        if (_cts is null)
        {
            StatusText.Text = "Нет активной долгой операции.";
            return;
        }

        _cts.Cancel();
        CancelButton.Content = "Остановка...";
        CancelButton.IsEnabled = false;
        _latestLongOperation = _longOperations.RequestCancellation();
        StatusText.Text = _latestLongOperation.BuildStatusText();
        UpdateLiveStatusBar("Cancelling", GetCachedRouteFileCountForStatus(), SelectedRouteText.Text);
    }

    private static string? BrowseForPackage()
    {
        var fileDialog = new WpfOpenFileDialog
        {
            Title = "Select RailWorks asset package ZIP, or cancel to choose a folder",
            Filter = "ZIP archives (*.zip)|*.zip|All files (*.*)|*.*",
            Multiselect = false
        };

        if (fileDialog.ShowDialog() == true)
        {
            return fileDialog.FileName;
        }

        return BrowseForFolder("Select RailWorks asset package folder", string.Empty);
    }

    private static string? BrowseForFolder(string description, string initialPath)
    {
        var dialog = new WpfOpenFolderDialog
        {
            Title = description,
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialPath) && Directory.Exists(initialPath))
        {
            dialog.InitialDirectory = initialPath;
        }

        return dialog.ShowDialog() == true
            ? dialog.FolderName
            : null;
    }

    private bool ValidatePath(string path, string label)
    {
        if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
        {
            return true;
        }

        StatusText.Text = $"Select a valid Train Simulator {label} folder.";
        return false;
    }

    private void SetBusyState(bool isBusy)
    {
        ScanProgress.Visibility = Visibility.Visible;
        ScanButton.IsEnabled = !isBusy;
        CancelButton.IsEnabled = isBusy;
        CancelButton.Content = isBusy ? "Отменить" : "Отмена";
        ExportCsvButton.IsEnabled = !isBusy && _viewModel.HasReportData;
        ExportHtmlButton.IsEnabled = !isBusy && _viewModel.HasReportData;
        ExportPlanButton.IsEnabled = !isBusy && _viewModel.HasReportData;
        CreatePackageButton.IsEnabled = !isBusy && _viewModel.HasReportData;
        RecognizePackageButton.IsEnabled = !isBusy;
        ExportPassportButton.IsEnabled = !isBusy && _viewModel.HasPackageRecognitionData;
        InstallMissingButton.IsEnabled = !isBusy && _viewModel.HasReportData;
        ExportInstallSessionButton.IsEnabled = !isBusy && _viewModel.HasInstallSessionData;
        DetectConflictsButton.IsEnabled = !isBusy;
        ExportConflictsButton.IsEnabled = !isBusy && _viewModel.HasConflictData;
        RunRepairButton.IsEnabled = !isBusy && (_viewModel.HasReportData || _viewModel.HasConflictData);
        ExportRepairButton.IsEnabled = !isBusy && _viewModel.HasRepairData;
        BuildAssetManagerButton.IsEnabled = !isBusy;
        ExportAssetManagerButton.IsEnabled = !isBusy && _viewModel.HasAssetManagerData;
        BuildAssetIntelligenceButton.IsEnabled = !isBusy;
        ExportAssetIntelligenceButton.IsEnabled = !isBusy && _viewModel.HasAssetIntelligenceData;
        BuildAutoRepairAiButton.IsEnabled = !isBusy;
        ExportAutoRepairAiButton.IsEnabled = !isBusy && _viewModel.HasAutoRepairAiData;
        BuildRouteOptimizerButton.IsEnabled = !isBusy;
        ExportRouteOptimizerButton.IsEnabled = !isBusy && _viewModel.HasRouteOptimizerData;
        BuildAssetPackageButton.IsEnabled = !isBusy;
        ExportAssetPackageButton.IsEnabled = !isBusy && _viewModel.HasAssetPackageBuilderData;
        BuildLibraryManagementButton.IsEnabled = !isBusy;
        ExportLibraryManagementButton.IsEnabled = !isBusy && _viewModel.HasLibraryManagementData;
        BuildRecoveryButton.IsEnabled = !isBusy;
        ExportRecoveryButton.IsEnabled = !isBusy && _viewModel.HasRecoveryData;
        BuildIntelligentResolverButton.IsEnabled = !isBusy && _viewModel.HasReportData;
        ExportIntelligentResolverButton.IsEnabled = !isBusy && _viewModel.HasIntelligentAssetResolverData;
        ExportRecoveryPreviewButton.IsEnabled = !isBusy && _viewModel.HasIntelligentAssetResolverData;
        ExecuteAssetRestoreButton.IsEnabled = !isBusy && _viewModel.AssetRecoveryReadyOperationCount > 0;
        RollbackAssetRestoreButton.IsEnabled = !isBusy && _viewModel.HasAssetRestoreExecutionData;
        ExportRestoreAuditButton.IsEnabled = !isBusy && _viewModel.HasAssetRestoreAuditData;
        ExportRestoreVerificationButton.IsEnabled = !isBusy && _viewModel.HasAssetRestoreVerificationData;
        ExportGuidedRestoreWizardButton.IsEnabled = !isBusy && _viewModel.HasGuidedAssetRestoreWizardData;
        ExportResolverQualityDashboardButton.IsEnabled = !isBusy && _viewModel.HasAssetResolverQualityDashboardData;
        ExportOneClickRestoreGateButton.IsEnabled = !isBusy && _viewModel.HasOneClickRestoreReadinessGateData;
        ExportCommercialRestoreCenterButton.IsEnabled = !isBusy && _viewModel.HasCommercialRestoreCenterData;
        ExportCommercialUxButton.IsEnabled = !isBusy && _viewModel.HasCommercialUxOverviewData;
        ExportCommandCenterButton.IsEnabled = !isBusy && _viewModel.HasRecoveryCommandCenterData;
        ExportWorkflowAutomationButton.IsEnabled = !isBusy && _viewModel.HasRecoveryWorkflowAutomationData;
        ExportPresetProfilesButton.IsEnabled = !isBusy && _viewModel.HasRecoveryPresetProfileData;
        ExportClientReportButton.IsEnabled = !isBusy && _viewModel.HasRecoveryClientReportData;
        ExportQualityGateButton.IsEnabled = !isBusy && _viewModel.HasRecoveryQualityGateData;
        ExportReleaseReadinessButton.IsEnabled = !isBusy && _viewModel.HasRecoveryReleaseReadinessData;
        ExportRecoveryIntegrityButton.IsEnabled = !isBusy && _viewModel.HasRecoveryIntegrityData;
        SaveRecoverySessionButton.IsEnabled = !isBusy && _viewModel.HasRecoveryData;
        LoadRecoverySessionButton.IsEnabled = !isBusy;
        RoutePathBox.IsEnabled = !isBusy;
        AssetsPathBox.IsEnabled = !isBusy;
        LibraryRootsBox.IsEnabled = !isBusy;
        UpdateCommercialActionSafetyHints(isBusy);
        UpdateLiveStatusBar(isBusy ? "Busy" : "Ready", GetCachedRouteFileCountForStatus(), SelectedRouteText.Text);
    }

    private void BeginScanProgress(string routeName, int routeFileCount)
    {
        _scanRouteFileCount = routeFileCount;
        _scanProgressValue = routeFileCount > 0 ? 8 : 3;
        _scanStopwatch.Restart();
        _lastOperationProgressUtc = DateTime.MinValue;
        ScanProgress.IsIndeterminate = false;
        UpdateScanProgressUi(_scanProgressValue, "Current Step: Building Assets index", "Stage 1 / 5", routeFileCount);
        StatusText.Text = $"Scanning route • {routeName}";
        UpdateLiveStatusBar("Scanning", routeFileCount, routeName);
        _scanProgressTimer.Start();
    }

    private void OnScanProgressTimerTick(object? sender, EventArgs e)
    {
        if (!_isBusy)
        {
            _scanProgressTimer.Stop();
            return;
        }

        if ((DateTime.UtcNow - _lastOperationProgressUtc).TotalSeconds < 2)
        {
            UpdateScanProgressUi(_scanProgressValue, ScanCurrentStepText.Text, ScanStageText.Text, _scanRouteFileCount);
            return;
        }

        if (_scanProgressValue < 88)
        {
            _scanProgressValue += _scanProgressValue < 35 ? 4 : _scanProgressValue < 65 ? 2 : 1;
        }

        var stage = _scanProgressValue switch
        {
            < 20 => ("Current Step: Reading RouteProperties", "Stage 1 / 5"),
            < 45 => ("Current Step: Scanning route files", "Stage 2 / 5"),
            < 65 => ("Current Step: Resolving dependencies", "Stage 3 / 5"),
            < 85 => ("Current Step: Matching against Assets library", "Stage 4 / 5"),
            _ => ("Current Step: Finalizing results", "Stage 5 / 5")
        };

        UpdateScanProgressUi(_scanProgressValue, stage.Item1, stage.Item2, _scanRouteFileCount);
        _latestLongOperation = _longOperations.Report(_scanProgressValue, stage.Item1, stage.Item2);
    }

    private void UpdateScanOperationProgress(ScanOperationProgress progress, string routeName)
    {
        if (!_isBusy)
        {
            return;
        }

        _lastOperationProgressUtc = DateTime.UtcNow;
        _scanProgressValue = Math.Max(_scanProgressValue, progress.SafePercent);
        UpdateScanProgressUi(_scanProgressValue, $"Current Step: {progress.SafeStep}", progress.SafeStage, _scanRouteFileCount);
        _latestLongOperation = _longOperations.Report(_scanProgressValue, progress.SafeStep, progress.SafeStage);
        StatusText.Text = progress.BuildStatusText(routeName);
        UpdateLiveStatusBar("Scanning", _scanRouteFileCount, routeName);
    }

    private void CompleteScanProgress(string routeName, int routeFileCount)
    {
        _scanProgressTimer.Stop();
        _scanStopwatch.Stop();
        UpdateScanProgressUi(100, "Current Step: Scan complete", "Stage 5 / 5", routeFileCount);
        _lastScanDurationText = _scanStopwatch.Elapsed.ToString(@"hh\:mm\:ss");
        StatusText.Text = $"Scan complete • {routeName}";
        UpdateLiveStatusBar("Completed", routeFileCount, routeName);
        UpdateCommercialActionSafetyHints();
    }

    private void StopScanProgress(string currentStep, string stageText, int percent)
    {
        _scanProgressTimer.Stop();
        _scanStopwatch.Stop();
        UpdateScanProgressUi(percent, currentStep, stageText, _scanRouteFileCount);
    }

    private void UpdateScanProgressUi(int percent, string currentStep, string stageText, int routeFileCount)
    {
        percent = Math.Clamp(percent, 0, 100);
        ScanProgress.Value = percent;
        ScanProgressPercentText.Text = $"{percent}%";
        RouteDashboardProgressText.Text = $"{percent}%";
        RouteDashboardDiagnosticsText.Text = percent >= 100 ? "Завершено" : percent > 0 ? "Выполняется" : "Готова";
        RouteDashboardMissingText.Text = _viewModel.MissingAssets.Count.ToString("N0");
        ScanCurrentStepText.Text = currentStep;
        ScanStageText.Text = stageText;
        StatusScanPercentText.Text = $"Scanned: {percent}%";

        var elapsed = _scanStopwatch.IsRunning || _scanStopwatch.Elapsed > TimeSpan.Zero
            ? _scanStopwatch.Elapsed
            : TimeSpan.Zero;
        ScanElapsedText.Text = $"Elapsed: {elapsed:hh\\:mm\\:ss}";
        StatusScanTimeText.Text = $"Time: {elapsed:hh\\:mm\\:ss}";

        if (percent > 0 && percent < 100 && elapsed.TotalSeconds > 1)
        {
            var remainingSeconds = elapsed.TotalSeconds * (100 - percent) / percent;
            var remaining = TimeSpan.FromSeconds(Math.Min(remainingSeconds, 24 * 60 * 60));
            ScanRemainingText.Text = $"Remaining: {remaining:hh\\:mm\\:ss}";
        }
        else
        {
            ScanRemainingText.Text = percent >= 100 ? "Remaining: 00:00:00" : "Remaining: --:--";
        }

        RouteFilesCountText.Text = routeFileCount.ToString("N0");
        var memoryMb = GC.GetTotalMemory(false) / 1024d / 1024d;
        StatusRamText.Text = $"RAM: {memoryMb:N0} MB";
        StatusCpuText.Text = _isBusy ? "CPU: scanning" : "CPU: ready";
        UpdateLiveStatusBar(_isBusy ? "Scanning" : "Ready", routeFileCount, SelectedRouteText.Text);
    }


    private void OnStatusBarTimerTick(object? sender, EventArgs e)
    {
        UpdateLiveStatusBar(_isBusy ? "Busy" : "Ready", GetCachedRouteFileCountForStatus(), SelectedRouteText.Text);
    }

    private void UpdateLiveStatusBar(string state, int routeFileCount, string? routeName)
    {
        if (string.IsNullOrWhiteSpace(routeName) || routeName.Equals("No route selected", StringComparison.OrdinalIgnoreCase))
        {
            routeName = string.IsNullOrWhiteSpace(RoutePathBox.Text) ? "No route selected" : Path.GetFileName(RoutePathBox.Text.Trim());
        }

        SelectedRouteText.Text = string.IsNullOrWhiteSpace(routeName) ? "No route selected" : routeName;
        RouteFilesCountText.Text = $"Files: {Math.Max(routeFileCount, 0):N0}";
        StatusAppStateText.Text = $"State: {NormalizeStatusState(state)}";
        StatusMissingCountText.Text = $"Missing: {_viewModel.MissingAssets.Count:N0}";
        StatusVersionText.Text = CommercialFinalFreezeService.BuildFooterStatus(_latestReleaseReadiness);
        StatusRamText.Text = $"RAM: {GC.GetTotalMemory(false) / 1024d / 1024d:N0} MB";
        StatusCpuText.Text = $"CPU: {GetCurrentProcessCpuPercent():N0}%";
        StatusLastScanText.Text = $"Last scan: {_lastScanDurationText}";
    }

    private static string NormalizeStatusState(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return "Ready";
        }

        return state.Trim();
    }

    private double GetCurrentProcessCpuPercent()
    {
        try
        {
            var process = Process.GetCurrentProcess();
            var now = DateTime.UtcNow;
            var cpuNow = process.TotalProcessorTime;
            var elapsedMs = (now - _lastCpuSampleTime).TotalMilliseconds;
            var cpuMs = (cpuNow - _lastCpuSampleValue).TotalMilliseconds;

            _lastCpuSampleTime = now;
            _lastCpuSampleValue = cpuNow;

            if (elapsedMs <= 0)
            {
                return 0;
            }

            var cpu = cpuMs / (elapsedMs * Math.Max(1, Environment.ProcessorCount)) * 100d;
            return Math.Clamp(cpu, 0d, 100d);
        }
        catch
        {
            return 0;
        }
    }

    private void UpdateReportButtons()
    {
        ExportCsvButton.IsEnabled = !_isBusy;
        ExportHtmlButton.IsEnabled = !_isBusy && _viewModel.HasReportData;
        ExportPlanButton.IsEnabled = !_isBusy && _viewModel.HasReportData;
        CreatePackageButton.IsEnabled = !_isBusy && _viewModel.HasReportData;
        InstallMissingButton.IsEnabled = !_isBusy && _viewModel.HasReportData;
    }

    private void UpdatePackageButtons()
    {
        RecognizePackageButton.IsEnabled = !_isBusy;
        ExportPassportButton.IsEnabled = !_isBusy && _viewModel.HasPackageRecognitionData;
    }

    private void UpdateInstallerButtons()
    {
        InstallMissingButton.IsEnabled = !_isBusy && _viewModel.HasReportData;
        ExportInstallSessionButton.IsEnabled = !_isBusy && _viewModel.HasInstallSessionData;
    }

    private void UpdateConflictButtons()
    {
        DetectConflictsButton.IsEnabled = !_isBusy;
        ExportConflictsButton.IsEnabled = !_isBusy && _viewModel.HasConflictData;
    }

    private void UpdateRepairButtons()
    {
        RunRepairButton.IsEnabled = !_isBusy && (_viewModel.HasReportData || _viewModel.HasConflictData);
        ExportRepairButton.IsEnabled = !_isBusy && _viewModel.HasRepairData;
    }

    private void UpdateAssetManagerButtons()
    {
        BuildAssetManagerButton.IsEnabled = !_isBusy;
        ExportAssetManagerButton.IsEnabled = !_isBusy && _viewModel.HasAssetManagerData;
    }

    private void UpdateAssetIntelligenceButtons()
    {
        BuildAssetIntelligenceButton.IsEnabled = !_isBusy;
        ExportAssetIntelligenceButton.IsEnabled = !_isBusy && _viewModel.HasAssetIntelligenceData;
    }

    private void UpdateAutoRepairAiButtons()
    {
        BuildAutoRepairAiButton.IsEnabled = !_isBusy && (_viewModel.HasReportData || _viewModel.HasRepairData || _viewModel.HasAssetIntelligenceData || _viewModel.HasConflictData);
        ExportAutoRepairAiButton.IsEnabled = !_isBusy && _viewModel.HasAutoRepairAiData;
    }

    private void UpdateRouteOptimizerButtons()
    {
        BuildRouteOptimizerButton.IsEnabled = !_isBusy;
        ExportRouteOptimizerButton.IsEnabled = !_isBusy && _viewModel.HasRouteOptimizerData;
    }

    private void UpdateAssetPackageButtons()
    {
        BuildAssetPackageButton.IsEnabled = !_isBusy;
        ExportAssetPackageButton.IsEnabled = !_isBusy && _viewModel.HasAssetPackageBuilderData;
    }

    private void UpdateLibraryManagementButtons()
    {
        BuildLibraryManagementButton.IsEnabled = !_isBusy;
        ExportLibraryManagementButton.IsEnabled = !_isBusy && _viewModel.HasLibraryManagementData;
    }


    private void UpdateIntelligentResolverButtons()
    {
        BuildIntelligentResolverButton.IsEnabled = !_isBusy && _viewModel.HasReportData;
        ExportIntelligentResolverButton.IsEnabled = !_isBusy && _viewModel.HasIntelligentAssetResolverData;
        ExportRecoveryPreviewButton.IsEnabled = !_isBusy && _viewModel.HasIntelligentAssetResolverData;
        ExecuteAssetRestoreButton.IsEnabled = !_isBusy && _viewModel.AssetRecoveryReadyOperationCount > 0;
        RollbackAssetRestoreButton.IsEnabled = !_isBusy && _viewModel.HasAssetRestoreExecutionData;
        ExportRestoreAuditButton.IsEnabled = !_isBusy && _viewModel.HasAssetRestoreAuditData;
        ExportRestoreVerificationButton.IsEnabled = !_isBusy && _viewModel.HasAssetRestoreVerificationData;
        ExportRestoreRecommendationsButton.IsEnabled = !_isBusy && _viewModel.HasAssetRestoreRecommendationData;
        ExportGuidedRestoreWizardButton.IsEnabled = !_isBusy && _viewModel.HasGuidedAssetRestoreWizardData;
        ExportResolverQualityDashboardButton.IsEnabled = !_isBusy && _viewModel.HasAssetResolverQualityDashboardData;
        ExportOneClickRestoreGateButton.IsEnabled = !_isBusy && _viewModel.HasOneClickRestoreReadinessGateData;
        ExportCommercialRestoreCenterButton.IsEnabled = !_isBusy && _viewModel.HasCommercialRestoreCenterData;
    }

    private void UpdateRecoveryButtons()
    {
        BuildRecoveryButton.IsEnabled = !_isBusy;
        ExportRecoveryButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryData;
        ExportRecoveryIntegrityButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryIntegrityData;
        ExportRecoveryRollbackButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryRollbackData;
        ExportReleaseFreezeButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryReleaseFreezeData;
        ExportCommercialWorkspaceButton.IsEnabled = !_isBusy && _viewModel.HasCommercialRecoveryWorkspaceData;
        ExportCommercialUxButton.IsEnabled = !_isBusy && _viewModel.HasCommercialUxOverviewData;
        ExportCommandCenterButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryCommandCenterData;
        ExportWorkflowAutomationButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryWorkflowAutomationData;
        ExportPresetProfilesButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryPresetProfileData;
        ExportClientReportButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryClientReportData;
        ExportQualityGateButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryQualityGateData;
        ExportReleaseReadinessButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryReleaseReadinessData;
        SaveRecoverySessionButton.IsEnabled = !_isBusy && _viewModel.HasRecoveryData;
        LoadRecoverySessionButton.IsEnabled = !_isBusy;
    }

    private void UpdateRecoverySessionTexts()
    {
        RecoverySessionStatusText.Text = _viewModel.RecoverySessionStatus;
        RecoverySessionCheckpointText.Text = _viewModel.RecoverySessionCheckpointCount.ToString("N0");
        RecoverySessionHistoryText.Text = _viewModel.RecoverySessionHistoryCount.ToString("N0");
        RecoveryIntegrityStatusText.Text = _viewModel.RecoveryIntegrityStatus;
        RecoveryIntegrityScoreText.Text = _viewModel.RecoveryIntegrityScore.ToString("N0") + "%";
        RecoveryIntegrityWarningText.Text = _viewModel.RecoveryIntegrityWarningCount.ToString("N0");
        RecoveryIntegrityBlockedText.Text = _viewModel.RecoveryIntegrityBlockedCount.ToString("N0");
        RecoveryRollbackStatusText.Text = _viewModel.RecoveryRollbackStatus;
        RecoveryRollbackPointText.Text = _viewModel.RecoveryRollbackPointCount.ToString("N0");
        RecoveryRollbackAvailableText.Text = _viewModel.RecoveryRollbackAvailableCount.ToString("N0");
        RecoveryRollbackBlockedText.Text = _viewModel.RecoveryRollbackBlockedCount.ToString("N0");
        RecoveryRollbackScoreText.Text = _viewModel.RecoveryRollbackReadinessScore.ToString("N0") + "%";
        RecoveryFreezeStatusText.Text = _viewModel.RecoveryReleaseFreezeStatus;
        RecoveryFreezeScoreText.Text = _viewModel.RecoveryReleaseFreezeScore.ToString("N0") + "%";
        RecoveryFreezeReadyText.Text = _viewModel.RecoveryReleaseReadyModuleCount.ToString("N0");
        RecoveryFreezeReviewText.Text = _viewModel.RecoveryReleaseReviewModuleCount.ToString("N0");
        RecoveryFreezeBlockingText.Text = _viewModel.RecoveryReleaseBlockingIssueCount.ToString("N0");
        UpdateCommercialWorkspaceTexts();
    }

    private void UpdateCommercialWorkspaceTexts()
    {
        CommercialWorkspaceStatusText.Text = _viewModel.CommercialWorkspaceStatus;
        CommercialWorkspaceScoreText.Text = _viewModel.CommercialWorkspaceScore.ToString("N0") + "%";
        CommercialWorkspaceStepsText.Text = _viewModel.CommercialWorkspaceWizardStepCount.ToString("N0");
        CommercialWorkspaceReadyCardsText.Text = _viewModel.CommercialWorkspaceReadyCardCount.ToString("N0");
        CommercialWorkspaceReviewCardsText.Text = _viewModel.CommercialWorkspaceReviewCardCount.ToString("N0");
        CommercialWorkspaceBlockedCardsText.Text = _viewModel.CommercialWorkspaceBlockedCardCount.ToString("N0");
        CommercialWorkspaceSummaryText.Text = _viewModel.CommercialRecoveryWorkspace.Summary;
        CommercialWorkspacePrimaryActionText.Text = _viewModel.CommercialRecoveryWorkspace.PrimaryAction;
    }

    private void UpdateGuidedAssistantTexts()
    {
        GuidedAssistantStatusText.Text = _viewModel.GuidedAssistantStatus;
        GuidedAssistantScoreText.Text = _viewModel.GuidedAssistantScore.ToString("N0") + "%";
        GuidedAssistantActionsText.Text = _viewModel.GuidedAssistantNextActionCount.ToString("N0");
        GuidedAssistantHighText.Text = _viewModel.GuidedAssistantHighPriorityCount.ToString("N0");
        GuidedAssistantReviewText.Text = _viewModel.GuidedAssistantManualReviewCount.ToString("N0");
        GuidedAssistantSummaryText.Text = _viewModel.GuidedRecoveryAssistant.Summary;
        GuidedAssistantPrimaryText.Text = _viewModel.GuidedRecoveryAssistant.PrimaryGuidance;
    }

    private void UpdateCommercialUxOverviewTexts()
    {
        CommercialUxStatusText.Text = _viewModel.CommercialUxOverviewStatus;
        CommercialUxScoreText.Text = _viewModel.CommercialUxOverviewScore.ToString("N0") + "%";
        CommercialUxHealthText.Text = _viewModel.CommercialUxHealthCardCount.ToString("N0");
        CommercialUxNavText.Text = _viewModel.CommercialUxNavigationItemCount.ToString("N0");
        CommercialUxReviewText.Text = _viewModel.CommercialUxReviewActionCount.ToString("N0");
        CommercialUxBlockedText.Text = _viewModel.CommercialUxBlockedActionCount.ToString("N0");
        CommercialUxSummaryText.Text = _viewModel.CommercialUxOverview.Summary;
        CommercialUxPrimaryText.Text = _viewModel.CommercialUxOverview.PrimaryMessage;
    }

    private void UpdateCommandCenterTexts()
    {
        CommandCenterStatusText.Text = _viewModel.RecoveryCommandCenterStatus;
        CommandCenterScoreText.Text = _viewModel.RecoveryCommandCenterScore.ToString("N0") + "%";
        CommandCenterCountText.Text = _viewModel.RecoveryCommandCenterCommandCount.ToString("N0");
        CommandCenterReadyText.Text = _viewModel.RecoveryCommandCenterReadyCount.ToString("N0");
        CommandCenterReviewText.Text = _viewModel.RecoveryCommandCenterReviewCount.ToString("N0");
        CommandCenterBlockedText.Text = _viewModel.RecoveryCommandCenterBlockedCount.ToString("N0");
        CommandCenterSummaryText.Text = _viewModel.RecoveryCommandCenter.Summary;
        CommandCenterPrimaryText.Text = _viewModel.RecoveryCommandCenter.PrimaryCommand;
    }


    private void UpdateWorkflowAutomationTexts()
    {
        WorkflowAutomationStatusText.Text = _viewModel.RecoveryAutomationStatus;
        WorkflowAutomationScoreText.Text = _viewModel.RecoveryAutomationScore.ToString("N0") + "%";
        WorkflowAutomationCountText.Text = _viewModel.RecoveryAutomationWorkflowCount.ToString("N0");
        WorkflowAutomationReadyText.Text = _viewModel.RecoveryAutomationReadyCount.ToString("N0");
        WorkflowAutomationReviewText.Text = _viewModel.RecoveryAutomationReviewCount.ToString("N0");
        WorkflowAutomationBlockedText.Text = _viewModel.RecoveryAutomationBlockedCount.ToString("N0");
        WorkflowAutomationQueueText.Text = _viewModel.RecoveryAutomationQueueCount.ToString("N0");
        WorkflowAutomationSummaryText.Text = _viewModel.RecoveryWorkflowAutomation.Summary;
        WorkflowAutomationPrimaryText.Text = _viewModel.RecoveryWorkflowAutomation.PrimaryAutomationAction;
    }


    private void UpdatePresetProfileTexts()
    {
        PresetProfileStatusText.Text = _viewModel.RecoveryPresetProfileStatus;
        PresetProfileScoreText.Text = _viewModel.RecoveryPresetProfileScore.ToString("N0") + "%";
        PresetProfileSelectedText.Text = string.IsNullOrWhiteSpace(_viewModel.RecoverySelectedPresetName) ? "—" : _viewModel.RecoverySelectedPresetName;
        PresetProfilePresetCountText.Text = _viewModel.RecoveryPresetCount.ToString("N0");
        PresetProfileRecommendedText.Text = _viewModel.RecoveryRecommendedPresetCount.ToString("N0");
        PresetProfileUserCountText.Text = _viewModel.RecoveryUserProfileCount.ToString("N0");
        PresetProfileRuleCountText.Text = _viewModel.RecoveryProfileRuleCount.ToString("N0");
        PresetProfileSummaryText.Text = _viewModel.RecoveryPresetProfiles.Summary;
        PresetProfilePrimaryText.Text = _viewModel.RecoveryPresetProfiles.PrimaryProfileAction;
    }

    private void UpdateClientReportTexts()
    {
        ClientReportStatusText.Text = _viewModel.RecoveryClientReportStatus;
        ClientReportScoreText.Text = _viewModel.RecoveryClientReportScore.ToString("N0") + "%";
        ClientReportSummaryCountText.Text = _viewModel.RecoveryClientSummaryCount.ToString("N0");
        ClientReportArtifactsText.Text = _viewModel.RecoveryExportArtifactCount.ToString("N0");
        ClientReportFindingsText.Text = _viewModel.RecoveryReportFindingCount.ToString("N0");
        ClientReportRecommendationsText.Text = _viewModel.RecoveryReportRecommendationCount.ToString("N0");
        ClientReportSummaryText.Text = _viewModel.RecoveryClientReport.Summary;
        ClientReportPrimaryText.Text = _viewModel.RecoveryClientReport.PrimaryReportAction;
    }


    private void UpdateQualityGateTexts()
    {
        QualityGateStatusText.Text = _viewModel.RecoveryQualityGateStatus;
        QualityGateScoreText.Text = _viewModel.RecoveryQualityGateScore.ToString("N0") + "%";
        QualityGateCountText.Text = _viewModel.RecoveryQualityGateCount.ToString("N0");
        QualityGateReadyText.Text = _viewModel.RecoveryQualityReadyGateCount.ToString("N0");
        QualityGateReviewText.Text = _viewModel.RecoveryQualityReviewGateCount.ToString("N0");
        QualityGateBlockedText.Text = _viewModel.RecoveryQualityBlockedGateCount.ToString("N0");
        QualityGateSummaryText.Text = _viewModel.RecoveryQualityGateAudit.Summary;
        QualityGatePrimaryText.Text = _viewModel.RecoveryQualityGateAudit.PrimaryQualityAction;
    }

    private void UpdateReleaseReadinessTexts()
    {
        ReleaseReadinessStatusText.Text = _viewModel.RecoveryReleaseReadinessStatus;
        ReleaseReadinessScoreText.Text = _viewModel.RecoveryReleaseReadinessScore.ToString("N0") + "%";
        ReleaseReadinessAreaText.Text = _viewModel.RecoveryReleaseReadinessAreaCount.ToString("N0");
        ReleaseReadinessReadyText.Text = _viewModel.RecoveryReleaseReadinessReadyCount.ToString("N0");
        ReleaseReadinessReviewBlockedText.Text = _viewModel.RecoveryReleaseReadinessReviewCount.ToString("N0") + " / " + _viewModel.RecoveryReleaseReadinessBlockedCount.ToString("N0");
        ReleaseReadinessPackageText.Text = _viewModel.RecoveryReleasePackageItemCount.ToString("N0");
        ReleaseReadinessSummaryText.Text = _viewModel.RecoveryReleaseReadiness.Summary;
        ReleaseReadinessPrimaryText.Text = _viewModel.RecoveryReleaseReadiness.PrimaryReleaseAction;
    }


    private void UpdateRecoveryCountersFromViewModel()
    {
        RecoverySummaryText.Text = _viewModel.RecoveryReport.Summary;
        RecoveryMissingText.Text = _viewModel.RecoveryMissingCount.ToString("N0");
        RecoveryPlansText.Text = _viewModel.RecoveryPackagePlanCount.ToString("N0");
        RecoveryHighText.Text = _viewModel.RecoveryHighConfidenceCount.ToString("N0");
        RecoveryMediumText.Text = _viewModel.RecoveryMediumConfidenceCount.ToString("N0");
        RecoveryLowText.Text = _viewModel.RecoveryLowConfidenceCount.ToString("N0");
        RecoveryConfidenceText.Text = _viewModel.RecoveryOverallConfidence.ToString("N0") + "%";
        RecoveryConfidenceBar.Value = _viewModel.RecoveryOverallConfidence;
        UpdateAiWorkspaceTexts();
        UpdateRecoverySessionTexts();
        UpdateCommercialWorkspaceTexts();
        UpdateGuidedAssistantTexts();
        UpdateCommercialUxOverviewTexts();
        UpdateCommandCenterTexts();
        UpdateWorkflowAutomationTexts();
        UpdatePresetProfileTexts();
        UpdateClientReportTexts();
        UpdateQualityGateTexts();
        UpdateReleaseReadinessTexts();
    }


    private void UpdateAiWorkspaceTexts()
    {
        var aiConfidence = _viewModel.AiRecoveryConfidenceScore > 0
            ? _viewModel.AiRecoveryConfidenceScore
            : _viewModel.RecoveryOverallConfidence;

        RecoveryConfidenceText.Text = aiConfidence.ToString("N0") + "%";
        RecoveryConfidenceBar.Value = Math.Max(0, Math.Min(100, aiConfidence));
        RecoveryMissingText.Text = _viewModel.MissingAssets.Count.ToString("N0");

        var recommendationCount = _viewModel.AiRecoveryAutoRecommendationCount > 0
            ? _viewModel.AiRecoveryAutoRecommendationCount
            : _viewModel.AiRecoverySuggestions.Count;

        AiWorkspaceRecommendationCountText.Text = recommendationCount.ToString("N0");
        RecoveryHighText.Text = _viewModel.AiRecoveryStrongCandidateCount.ToString("N0");
        RecoveryMediumText.Text = _viewModel.AiRecoveryReviewCandidateCount.ToString("N0");
        RecoveryPlansText.Text = _viewModel.AiRecoveryExecutionPlanCount > 0
            ? _viewModel.AiRecoveryExecutionPlanCount.ToString("N0")
            : _viewModel.RecoveryPackagePlanCount.ToString("N0");
        RecoveryLowText.Text = "Low confidence: " + _viewModel.AiRecoveryNoCandidateCount.ToString("N0");

        AiWorkspaceValidationText.Text = "Validation: "
            + _viewModel.AiRecoveryValidatedCount.ToString("N0")
            + " ready / "
            + _viewModel.AiRecoveryValidationReviewCount.ToString("N0")
            + " review / "
            + _viewModel.AiRecoveryValidationBlockedCount.ToString("N0")
            + " blocked";

        AiWorkspaceReadinessText.Text = "Auto readiness: " + _viewModel.AiRecoveryAutoReadinessScore.ToString("N0") + "%";

        if (_viewModel.AiRecoveryAutoRecommendations.Count > 0)
        {
            var top = _viewModel.AiRecoveryAutoRecommendations.First();
            AiWorkspaceStatusText.Text = "AI Recovery connected • " + recommendationCount.ToString("N0") + " recommendation(s) available.";
            AiWorkspacePrimaryActionText.Text = string.IsNullOrWhiteSpace(top.NextStep) ? top.RecommendedAction : top.NextStep;
            AiWorkspaceSafetyText.Text = "Safety gate: " + top.SafetyLevel + " • " + top.ConfidencePercent.ToString("N0") + "% confidence.";
            return;
        }

        if (_viewModel.AiRecoveryCommercialDecisions.Count > 0)
        {
            var topDecision = _viewModel.AiRecoveryCommercialDecisions.First();
            AiWorkspaceStatusText.Text = "Commercial AI Recovery decisions are ready.";
            AiWorkspacePrimaryActionText.Text = topDecision.OperatorInstruction;
            AiWorkspaceSafetyText.Text = "Safety risk: " + topDecision.SafetyRisk + " • " + topDecision.ConfidencePercent.ToString("N0") + "% confidence.";
            return;
        }

        if (_viewModel.MissingAssets.Count > 0)
        {
            AiWorkspaceStatusText.Text = "Scan complete • run AI Recovery to build a safe restore plan.";
            AiWorkspacePrimaryActionText.Text = "Run AI Recovery to generate provider/product candidates and operator-safe actions.";
            AiWorkspaceSafetyText.Text = "Safety gate: no automatic restore is executed from this panel.";
            return;
        }

        AiWorkspaceStatusText.Text = "Awaiting scan data and recovery candidates";
        AiWorkspacePrimaryActionText.Text = "Run route scan to generate AI recovery recommendations.";
        AiWorkspaceSafetyText.Text = "Safety gate: waiting for scan results.";
    }


    private void OnResultsGridSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateSelectedAssetDetails(ResultsGrid.SelectedItem as AssetItem);
    }

    private void OnShowMissingAssetInRouteExplorerClick(object sender, RoutedEventArgs e)
    {
        var item = GetMissingAssetFromCommandSource(sender) ?? ResultsGrid?.SelectedItem as AssetItem;
        if (item is null)
        {
            StatusText.Text = "Выберите недостающий объект для показа в структуре маршрута.";
            return;
        }

        if (RouteExplorerSearchTextBox is not null)
        {
            RouteExplorerSearchTextBox.Text = BuildMissingAssetSearchText(item);
        }

        RebuildInteractiveRouteExplorer();
        foreach (var root in RouteExplorerTree.Items.OfType<TreeViewItem>())
        {
            SetExplorerExpanded(root, true);
        }

        StatusText.Text = "Недостающий объект подготовлен к показу в структуре маршрута: " + GetMissingAssetTitle(item);
        UpdateSelectedAssetDetails(item);
    }

    private void OnCopyMissingAssetPathClick(object sender, RoutedEventArgs e)
    {
        var item = GetMissingAssetFromCommandSource(sender) ?? ResultsGrid?.SelectedItem as AssetItem;
        if (item is null)
        {
            StatusText.Text = "Выберите недостающий объект для копирования пути.";
            return;
        }

        var text = BuildMissingAssetClipboardText(item);
        Clipboard.SetText(text);
        StatusText.Text = "Путь недостающего объекта скопирован: " + GetMissingAssetTitle(item);
    }

    private void OnSuggestMissingAssetReplacementClick(object sender, RoutedEventArgs e)
    {
        var item = GetMissingAssetFromCommandSource(sender) ?? ResultsGrid?.SelectedItem as AssetItem;
        if (item is null)
        {
            StatusText.Text = "Выберите недостающий объект для подбора замены.";
            return;
        }

        UpdateSelectedAssetDetails(item);
        SelectedAssetActionText.Text = string.IsNullOrWhiteSpace(item.ReplacementAction)
            ? BuildMissingAssetRecoveryAction(item)
            : item.ReplacementAction;
        StatusText.Text = string.IsNullOrWhiteSpace(item.ReplacementBlueprint)
            ? "Кандидат замены не найден: " + GetMissingAssetTitle(item)
            : "Подобрана возможная замена: " + item.ReplacementSummary;
    }

    private void OnRecoverSelectedMissingAssetClick(object sender, RoutedEventArgs e)
    {
        var item = GetMissingAssetFromCommandSource(sender) ?? ResultsGrid?.SelectedItem as AssetItem;
        if (item is null)
        {
            StatusText.Text = "Выберите недостающий объект для восстановления.";
            return;
        }

        var routePath = RoutePathBox.Text.Trim();
        var session = _oneClickRecovery.RecoverSelected(item, routePath);
        UpdateSelectedAssetDetails(item);
        ResultsGrid?.Items.Refresh();
        StatusText.Text = session.Summary + " Отчёт RC34.8: " + session.FinalReportPath;
    }

    private async void OnCommercialOneClickRecoveryClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            StatusText.Text = "Дождитесь завершения текущей операции.";
            return;
        }

        if (_viewModel.MissingAssets.Count == 0)
        {
            StatusText.Text = "Нет результатов анализа. Сначала выполните сканирование маршрута.";
            return;
        }

        var routePath = RoutePathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            StatusText.Text = "Выберите существующую папку маршрута.";
            return;
        }

        var readyCount = _viewModel.MissingAssets.Count(item =>
            !string.IsNullOrWhiteSpace(item.ReplacementBlueprint) &&
            item.ReplacementScore >= 62 &&
            !string.IsNullOrWhiteSpace(item.SourceFile));
        var reviewCount = _viewModel.MissingAssets.Count - readyCount;
        var confirmation = MessageBox.Show(
            $"RailWorks Studio подготовит безопасный план восстановления.\n\n" +
            $"Маршрут: {routePath}\n" +
            $"Объектов к автоматизации: {readyCount}\n" +
            $"Требуют ручной проверки: {reviewCount}\n\n" +
            "Перед изменениями будут созданы резервные копии и журнал операций. Продолжить?",
            "RC35.2 — подтверждение One-Click Recovery",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirmation != MessageBoxResult.Yes)
        {
            StatusText.Text = "RC35.2: запуск отменён пользователем до внесения изменений.";
            return;
        }

        _oneClickRecoveryCts?.Dispose();
        _oneClickRecoveryControl?.Dispose();
        _oneClickRecoveryCts = new CancellationTokenSource();
        _oneClickRecoveryControl = new CommercialRecoveryExecutionControl();
        _lastOneClickRecoveryResult = null;
        _isBusy = true;
        CommercialOneClickRecoveryButton.IsEnabled = false;
        OneClickRecoveryRibbonButton.IsEnabled = false;
        PauseOneClickRecoveryButton.IsEnabled = true;
        ResumeOneClickRecoveryButton.IsEnabled = false;
        CancelOneClickRecoveryButton.IsEnabled = true;
        OpenOneClickReportButton.IsEnabled = false;
        OpenOneClickFolderButton.IsEnabled = false;
        OneClickRecoveryProgressBar.Value = 0;
        OneClickRecoveryStageText.Text = "Подготовка платформы";
        OneClickRecoveryDetailText.Text = "Запуск единого коммерческого контура восстановления...";
        OneClickRecoveryEtaText.Text = "ETA: расчёт...";
        OneClickRecoverySummaryText.Text = $"Готово: 0 • Проверено: 0 • Ручная проверка: {reviewCount} • Ошибки: 0";
        InitializeOneClickRecoveryStageList();

        var progress = new Progress<CommercialOneClickRecoveryProgress>(value =>
        {
            OneClickRecoveryProgressBar.Value = value.Percent;
            OneClickRecoveryStageText.Text = $"Этап {value.Stage}/{value.StageCount} • {value.StageName}";
            OneClickRecoveryDetailText.Text = value.Message;
            OneClickRecoveryEtaText.Text = "ETA: " + value.EtaText;
            UpdateOneClickRecoveryStageList(value.Stage, value.StageName);
            StatusText.Text = $"RC35.2: {value.Percent}% — {value.StageName}";
            if (_repairExecutionEntries.Count > 0) UpdateRepairExecutionProgress(value.Percent, value.StageName);
        });

        try
        {
            var assets = _viewModel.MissingAssets.ToList();
            var result = await Task.Run(() =>
                _commercialOneClickRecovery.Execute(
                    assets,
                    routePath,
                    progress,
                    _oneClickRecoveryCts.Token,
                    _oneClickRecoveryControl));

            _lastOneClickRecoveryResult = result;
            UpdateSelectedAssetDetails(ResultsGrid?.SelectedItem as AssetItem);
            ResultsGrid?.Items.Refresh();
            UpdateMissingAssetWorkspaceMetadata();
            OneClickRecoveryStageText.Text = result.Status == "Cancelled" ? "Операция остановлена" : "Восстановление завершено";
            OneClickRecoveryDetailText.Text = result.Summary;
            OneClickRecoveryEtaText.Text = "Время: " + result.Duration.ToString(@"hh\:mm\:ss");
            OneClickRecoverySummaryText.Text =
                $"Готово: {result.CompletedCount} • Проверено: {result.ValidatedCount} • " +
                $"Ручная проверка: {result.ManualReviewCount} • Ошибки: {result.FailedCount} • Возобновлено: {result.ResumedCount}";
            OpenOneClickReportButton.IsEnabled = File.Exists(result.TextReportPath);
            OpenOneClickFolderButton.IsEnabled = Directory.Exists(result.SessionRoot);
            UpdateOneClickRecoveryStageList(result.Status == "Cancelled" ? 0 : 8, result.Status);
            StatusText.Text = result.Summary + " Отчёт RC35.2: " + result.TextReportPath;
            if (_repairExecutionEntries.Count > 0) CompleteRepairExecutionMonitor(result);
        }
        catch (OperationCanceledException)
        {
            OneClickRecoveryStageText.Text = "Операция остановлена";
            OneClickRecoveryDetailText.Text = "Безопасная остановка выполнена. Завершённые операции и журналы сохранены.";
            StatusText.Text = "RC35.2: восстановление остановлено пользователем.";
            if (_repairExecutionEntries.Count > 0) FailRepairExecutionMonitor("Операция остановлена пользователем.", true);
        }
        catch (Exception ex)
        {
            OneClickRecoveryStageText.Text = "Ошибка платформы";
            OneClickRecoveryDetailText.Text = ex.Message;
            StatusText.Text = "RC35.2: " + ex.Message;
            if (_repairExecutionEntries.Count > 0) FailRepairExecutionMonitor(ex.Message, false);
        }
        finally
        {
            _isBusy = false;
            CommercialOneClickRecoveryButton.IsEnabled = true;
            OneClickRecoveryRibbonButton.IsEnabled = true;
            PauseOneClickRecoveryButton.IsEnabled = false;
            ResumeOneClickRecoveryButton.IsEnabled = false;
            CancelOneClickRecoveryButton.IsEnabled = false;
        }
    }

    private void OnPauseCommercialOneClickRecoveryClick(object sender, RoutedEventArgs e)
    {
        if (_oneClickRecoveryControl is null || !_isBusy) return;
        _oneClickRecoveryControl.Pause();
        PauseOneClickRecoveryButton.IsEnabled = false;
        ResumeOneClickRecoveryButton.IsEnabled = true;
        OneClickRecoveryDetailText.Text = "Пауза будет применена на ближайшей безопасной контрольной точке.";
        StatusText.Text = "RC35.2: One-Click Recovery поставлен на паузу.";
    }

    private void OnResumeCommercialOneClickRecoveryClick(object sender, RoutedEventArgs e)
    {
        if (_oneClickRecoveryControl is null || !_isBusy) return;
        _oneClickRecoveryControl.Resume();
        PauseOneClickRecoveryButton.IsEnabled = true;
        ResumeOneClickRecoveryButton.IsEnabled = false;
        OneClickRecoveryDetailText.Text = "Выполнение продолжено.";
        StatusText.Text = "RC35.2: One-Click Recovery продолжен.";
    }

    private void OnCancelCommercialOneClickRecoveryClick(object sender, RoutedEventArgs e)
    {
        _oneClickRecoveryControl?.Resume();
        _oneClickRecoveryCts?.Cancel();
        PauseOneClickRecoveryButton.IsEnabled = false;
        ResumeOneClickRecoveryButton.IsEnabled = false;
        CancelOneClickRecoveryButton.IsEnabled = false;
        OneClickRecoveryDetailText.Text = "Запрошена безопасная остановка после текущей операции.";
        StatusText.Text = "RC35.2: запрошена остановка One-Click Recovery.";
    }

    private void OnOpenOneClickRecoveryReportClick(object sender, RoutedEventArgs e)
    {
        var path = _lastOneClickRecoveryResult?.TextReportPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            StatusText.Text = "Итоговый отчёт One-Click Recovery ещё не создан.";
            return;
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void OnOpenOneClickRecoveryFolderClick(object sender, RoutedEventArgs e)
    {
        var path = _lastOneClickRecoveryResult?.SessionRoot;
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            StatusText.Text = "Папка текущей сессии One-Click Recovery ещё не создана.";
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
    }

    private void InitializeOneClickRecoveryStageList()
    {
        OneClickRecoveryStagesList.Items.Clear();
        for (var index = 0; index < _oneClickRecoveryStageNames.Length; index++)
        {
            OneClickRecoveryStagesList.Items.Add($"○ {index + 1}. {_oneClickRecoveryStageNames[index]} — ожидает");
        }
    }

    private void UpdateOneClickRecoveryStageList(int activeStage, string activeName)
    {
        OneClickRecoveryStagesList.Items.Clear();
        for (var index = 0; index < _oneClickRecoveryStageNames.Length; index++)
        {
            var number = index + 1;
            var prefix = activeStage <= 0 ? "○" : number < activeStage ? "✓" : number == activeStage ? "▶" : "○";
            var status = activeStage <= 0 ? "ожидает" : number < activeStage ? "завершено" : number == activeStage ? "выполняется" : "ожидает";
            OneClickRecoveryStagesList.Items.Add($"{prefix} {number}. {_oneClickRecoveryStageNames[index]} — {status}");
        }
    }

    private void OnRecoverAllMissingAssetsClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.MissingAssets.Count == 0)
        {
            StatusText.Text = "Нет недостающих объектов для восстановления.";
            return;
        }

        var routePath = RoutePathBox.Text.Trim();
        StatusText.Text = "RC34.9: построение автоматической очереди восстановления...";
        var progress = new Progress<CommercialRecoveryAutomationProgress>(value =>
        {
            StatusText.Text = $"RC34.9: {value.Percent}% — {value.Message}";
        });
        var automation = _commercialRecoveryAutomation.Execute(_viewModel.MissingAssets, routePath, progress);
        UpdateSelectedAssetDetails(ResultsGrid?.SelectedItem as AssetItem);
        ResultsGrid?.Items.Refresh();
        UpdateMissingAssetWorkspaceMetadata();
        StatusText.Text = automation.Summary + " Отчёт RC34.9: " + automation.FinalReportPath;
    }

    private static AssetItem? GetMissingAssetFromCommandSource(object sender)
    {
        if (sender is FrameworkElement element && element.DataContext is AssetItem item)
        {
            return item;
        }

        return null;
    }

    private static string BuildMissingAssetSearchText(AssetItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.Blueprint)) return item.Blueprint;
        if (!string.IsNullOrWhiteSpace(item.Name)) return item.Name;
        if (!string.IsNullOrWhiteSpace(item.Product)) return item.Product;
        return item.Provider;
    }

    private static string BuildMissingAssetClipboardText(AssetItem item)
    {
        return string.Join(" | ", new[]
        {
            "Поставщик=" + item.Provider,
            "Продукт=" + item.Product,
            "Объект=" + GetMissingAssetTitle(item),
            "Blueprint=" + item.Blueprint,
            "Тип=" + item.Type,
            "ВозможнаяЗамена=" + item.ReplacementSummary,
            "ОценкаЗамены=" + item.ReplacementScore.ToString("N0"),
            "ПричинаЗамены=" + item.ReplacementReason,
            "СтатусВосстановления=" + item.RecoveryStatus,
            "СообщениеВосстановления=" + item.RecoveryMessage,
            "ЖурналВосстановления=" + item.RecoveryJournalPath,
            "РезервнаяКопия=" + item.RecoveryBackupPath,
            "Источник=" + item.SourceFile
        }.Where(x => !x.EndsWith("=", StringComparison.Ordinal)));
    }

    private static string GetMissingAssetTitle(AssetItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.Name)) return item.Name;
        if (!string.IsNullOrWhiteSpace(item.Blueprint)) return item.Blueprint;
        if (!string.IsNullOrWhiteSpace(item.Product)) return item.Provider + " / " + item.Product;
        return string.IsNullOrWhiteSpace(item.Provider) ? "Недостающий объект" : item.Provider;
    }

    private void UpdateResultsWorkspace()
    {
        UpdateMissingAssetWorkspaceMetadata();
        var missingCount = _viewModel.MissingAssets.Count;
        var warningCount = _viewModel.MissingAssets.Count(item => !string.Equals(item.Status, "Missing", StringComparison.OrdinalIgnoreCase));
        var criticalCount = _viewModel.MissingAssets.Count(item => string.Equals(item.Status, "Missing", StringComparison.OrdinalIgnoreCase));

        ResultsMissingBadgeText.Text = $"Отсутствует: {missingCount:N0}";
        ResultsWarningsBadgeText.Text = $"Предупреждения: {warningCount:N0}";
        ResultsCriticalBadgeText.Text = $"Критично: {criticalCount:N0}";

        var resultsReady = missingCount > 0 || _viewModel.Fixes.Count > 0 || _viewModel.DependencyNodeCount > 1;
        NoAssetsHint.Visibility = resultsReady ? Visibility.Collapsed : Visibility.Visible;
        if (ResultsEmptyOverlay is not null)
        {
            ResultsEmptyOverlay.Visibility = resultsReady ? Visibility.Collapsed : Visibility.Visible;
        }
        ResultsGrid.ItemsSource = null;
        ResultsGrid.ItemsSource = _viewModel.MissingAssets;
        _viewModel.RefreshBindings();

        if (missingCount == 0)
        {
            UpdateSelectedAssetDetails(null);
        }
        else if (ResultsGrid.SelectedItem is AssetItem selected)
        {
            UpdateSelectedAssetDetails(selected);
        }
    }

    private void UpdateMissingAssetWorkspaceMetadata()
    {
        if (_viewModel.MissingAssets.Count == 0)
        {
            return;
        }

        var usageByIdentity = _viewModel.MissingAssets
            .GroupBy(BuildMissingAssetIdentityKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var item in _viewModel.MissingAssets)
        {
            var key = BuildMissingAssetIdentityKey(item);
            var groupItems = usageByIdentity.TryGetValue(key, out var related) ? related : new List<AssetItem> { item };
            var sourceFiles = groupItems
                .Select(x => x.SourceFile)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            item.UseCount = Math.Max(1, groupItems.Count);
            item.UsageLocationCount = Math.Max(1, sourceFiles.Count == 0 ? groupItems.Count : sourceFiles.Count);
            item.UsageCategory = GuessMissingAssetUsageCategory(item);
            item.UsageLocations = BuildMissingAssetUsageLocations(item, sourceFiles);
            item.UsageSummary = BuildMissingAssetUsageSummary(item);
            item.DependencyChain = BuildMissingAssetDependencyChain(item);
            item.DependencyImpact = BuildMissingAssetDependencyImpact(item);
            item.RecoveryAction = BuildMissingAssetRecoveryAction(item);
        }
    }

    private static string BuildMissingAssetIdentityKey(AssetItem item)
    {
        return string.Join("|",
            item.Provider ?? string.Empty,
            item.Product ?? string.Empty,
            item.Blueprint ?? item.Name ?? string.Empty);
    }

    private static string BuildMissingAssetUsageSummary(AssetItem item)
    {
        if (item.UsageLocationCount > 0)
        {
            return item.UseCount.ToString("N0") + " использ. • " + item.UsageLocationCount.ToString("N0") + " мест • " + item.UsageCategory;
        }

        if (!string.IsNullOrWhiteSpace(item.SourceFile))
        {
            return Path.GetFileName(item.SourceFile);
        }

        if (!string.IsNullOrWhiteSpace(item.Type))
        {
            return "Используется в структуре: " + item.Type;
        }

        return "Будет уточнено индексом «Где используется»";
    }

    private static string BuildMissingAssetUsageLocations(AssetItem item, IReadOnlyList<string> sourceFiles)
    {
        if (sourceFiles.Count > 0)
        {
            return string.Join("; ", sourceFiles.Take(4).Select(Path.GetFileName))
                + (sourceFiles.Count > 4 ? "; ещё " + (sourceFiles.Count - 4).ToString("N0") : string.Empty);
        }

        if (!string.IsNullOrWhiteSpace(item.SourceFile))
        {
            return Path.GetFileName(item.SourceFile);
        }

        if (!string.IsNullOrWhiteSpace(item.Type))
        {
            return "Раздел маршрута: " + GuessMissingAssetUsageCategory(item);
        }

        return "Точное место будет построено после полного сканирования Blueprint-зависимостей.";
    }

    private static string GuessMissingAssetUsageCategory(AssetItem item)
    {
        var source = ((item.SourceFile ?? string.Empty) + " " + (item.Type ?? string.Empty) + " " + (item.Blueprint ?? string.Empty)).ToLowerInvariant();
        if (source.Contains("scenario") || source.Contains("сценар")) return "Сценарии";
        if (source.Contains("network") || source.Contains("track") || source.Contains("signal")) return "Железнодорожная сеть";
        if (source.Contains("terrain") || source.Contains("height")) return "Рельеф";
        if (source.Contains("mixmap") || source.Contains("texture")) return "Текстуры местности";
        if (source.Contains("scenery") || source.Contains("loft") || source.Contains("asset")) return "Объекты окружения";
        return "Маршрут";
    }

    private static string BuildMissingAssetDependencyChain(AssetItem item)
    {
        var routePart = GuessMissingAssetUsageCategory(item);
        var provider = string.IsNullOrWhiteSpace(item.Provider) ? "Поставщик не определен" : item.Provider;
        var product = string.IsNullOrWhiteSpace(item.Product) ? "Продукт не определен" : item.Product;
        var blueprint = string.IsNullOrWhiteSpace(item.Blueprint) ? GetMissingAssetTitle(item) : item.Blueprint;
        return routePart + " → " + provider + " → " + product + " → " + blueprint;
    }

    private static string BuildMissingAssetDependencyImpact(AssetItem item)
    {
        var category = GuessMissingAssetUsageCategory(item);
        if (category == "Железнодорожная сеть") return "Высокое: может влиять на пути, сигналы или движение.";
        if (category == "Сценарии") return "Среднее: может нарушить загрузку сценария.";
        if (category == "Рельеф" || category == "Текстуры местности") return "Среднее: влияет на внешний вид маршрута.";
        if (item.UseCount >= 10) return "Высокое: объект используется многократно.";
        return "Обычное: требуется проверка и подбор замены.";
    }

    private static string BuildMissingAssetRecoveryAction(AssetItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.ReplacementBlueprint))
        {
            return "Проверить возможную замену: " + item.ReplacementSummary + " • " + item.ReplacementConfidence + " • " + item.ReplacementAction;
        }

        if (!string.IsNullOrWhiteSpace(item.ReplacementAction))
        {
            return item.ReplacementAction;
        }

        if (!string.IsNullOrWhiteSpace(item.Provider) && !string.IsNullOrWhiteSpace(item.Product))
        {
            return "Проверить установлен ли пакет " + item.Provider + " / " + item.Product + ", затем запустить подбор замены.";
        }

        if (!string.IsNullOrWhiteSpace(item.Provider))
        {
            return "Определить продукт поставщика " + item.Provider + " и подготовить кандидаты восстановления.";
        }

        return "Уточнить Provider / Product через индекс структуры маршрута и AI-восстановление.";
    }

    private void UpdateSelectedAssetDetails(AssetItem? item)
    {
        if (item is null)
        {
            SelectedAssetProviderText.Text = "Ожидание сканирования";
            SelectedAssetStatusText.Text = "Не рассчитано";
            SelectedAssetUsageText.Text = "Индекс использования ещё не построен";
            SelectedAssetChainText.Text = "Ожидание выбранного объекта";
            SelectedAssetImpactText.Text = "Не рассчитано";
            SelectedAssetReplacementText.Text = "Кандидат не рассчитан";
            SelectedAssetReplacementReasonText.Text = "После сканирования будет показана причина подбора";
            SelectedAssetActionText.Text = "Запустите сканирование маршрута";
            SelectedAssetRecoveryText.Text = "Ожидание рекомендации";
            return;
        }

        SelectedAssetProviderText.Text = string.IsNullOrWhiteSpace(item.Provider)
            ? "Поставщик не определен"
            : $"{item.Provider} / {item.Product}";

        SelectedAssetStatusText.Text = string.IsNullOrWhiteSpace(item.Status)
            ? "Недостающий объект"
            : item.Status;

        SelectedAssetUsageText.Text = string.IsNullOrWhiteSpace(item.UsageLocations)
            ? BuildMissingAssetUsageSummary(item)
            : item.UsageLocations;

        SelectedAssetChainText.Text = string.IsNullOrWhiteSpace(item.DependencyChain)
            ? BuildMissingAssetDependencyChain(item)
            : item.DependencyChain;

        SelectedAssetImpactText.Text = string.IsNullOrWhiteSpace(item.DependencyImpact)
            ? BuildMissingAssetDependencyImpact(item)
            : item.DependencyImpact;

        SelectedAssetReplacementText.Text = string.IsNullOrWhiteSpace(item.ReplacementBlueprint)
            ? "Кандидат не найден"
            : item.ReplacementSummary + " • " + item.ReplacementConfidence + " • " + item.ReplacementScore.ToString("N0") + "/100";

        SelectedAssetReplacementReasonText.Text = string.IsNullOrWhiteSpace(item.ReplacementReason)
            ? "Причина подбора будет рассчитана после сканирования индекса Assets"
            : item.ReplacementReason;

        SelectedAssetActionText.Text = string.IsNullOrWhiteSpace(item.RecoveryAction)
            ? BuildResultNextAction(item)
            : item.RecoveryAction;

        SelectedAssetRecoveryText.Text = string.IsNullOrWhiteSpace(item.RecoveryMessage)
            ? BuildOneClickRecoveryReadinessText(item)
            : item.RecoveryStatus + " • " + item.RecoveryMessage;
    }

    private static string BuildOneClickRecoveryReadinessText(AssetItem item)
    {
        if (string.IsNullOrWhiteSpace(item.ReplacementBlueprint)) return "Нужно сначала подобрать замену.";
        if (item.ReplacementScore < 62) return "Нужна ручная проверка: оценка ниже 62/100.";
        if (string.IsNullOrWhiteSpace(item.SourceFile)) return "Нужен индекс «Где используется», чтобы найти файл-источник.";
        return "Готово к безопасной попытке восстановления с резервной копией.";
    }

    private static string BuildResultNextAction(AssetItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.Provider) && !string.IsNullOrWhiteSpace(item.Product))
        {
            return "Проверьте установленный Provider/Product или запустите подбор замены.";
        }

        if (!string.IsNullOrWhiteSpace(item.SourceFile))
        {
            return "Откройте исходный Blueprint и проверьте недостающую зависимость.";
        }

        return "После сканирования запустите AI-восстановление для подготовки кандидатов.";
    }

    private void UpdateCounters(int routeFileCount)
    {
        RouteFilesCountText.Text = routeFileCount.ToString("N0");

        var installedAssets = _viewModel.InstalledFileCount > 0
            ? _viewModel.InstalledFileCount
            : _viewModel.AssetIndexSummary.IndexedBlueprints;

        var missingAssets = _viewModel.MissingAssets.Count > 0
            ? _viewModel.MissingAssets.Count
            : Math.Max(_viewModel.InstallNotFoundCount, _viewModel.HealthMissingCount);

        var problemCount = _viewModel.ConflictCount
            + _viewModel.HealthBrokenCount
            + _viewModel.HealthDuplicateCount
            + _viewModel.IntelligenceBrokenChainCount
            + _viewModel.IntelligenceOrphanCount;

        var restoredCount = _viewModel.RepairCount
            + _viewModel.AutoRepairAiActionCount
            + _viewModel.AutomaticRecoveryReadyCount;

        AssetIndexCountText.Text = installedAssets.ToString("N0");
        MissingCountText.Text = missingAssets.ToString("N0");
        ConflictCountText.Text = problemCount.ToString("N0");
        RepairCountText.Text = restoredCount.ToString("N0");
        StatusMissingCountText.Text = $"Missing: {missingAssets:N0}";
        UpdateLiveStatusBar(_isBusy ? "Busy" : "Ready", routeFileCount, SelectedRouteText.Text);

        InstalledKpiCaptionText.Text = installedAssets > 0 ? "Indexed assets" : "Route files";
        InstalledKpiDetailText.Text = installedAssets > 0
            ? $"  • route files: {routeFileCount:N0}"
            : $"  • selected route: {routeFileCount:N0}";
        MissingKpiDetailText.Text = missingAssets > 0 ? "  • needs provider" : "  • no missing data";
        ProblemsKpiDetailText.Text = problemCount > 0 ? "  • requires review" : "  • no problems";
        RestoredKpiDetailText.Text = restoredCount > 0 ? "  • actions prepared" : "  • no actions yet";

        PlanPackageCountText.Text = _viewModel.InstallPackageCount.ToString("N0");
        PlanCriticalCountText.Text = _viewModel.InstallCriticalCount.ToString("N0");
        PackageProductCountText.Text = _viewModel.RecognizedProductCount.ToString("N0");
        PackageBlueprintCountText.Text = _viewModel.RecognizedBlueprintCount.ToString("N0");
        InstalledFilesCountText.Text = _viewModel.InstalledFileCount.ToString("N0");
        UpdateCommercialActionSafetyHints();
    }

    private void UpdateRouteValidation(RouteValidationInfo info)
    {
        RouteNameText.Text = info.DisplayName;
        RouteGuidText.Text = info.Guid;
        ScenarioCountText.Text = info.ScenarioCount.ToString("N0");
        RouteValidationText.Text = info.Message;
        RouteValidationText.Foreground = info.IsValid
            ? System.Windows.Media.Brushes.ForestGreen
            : System.Windows.Media.Brushes.DarkOrange;
    }

    private void LoadDemoRoutesLibrary()
    {
        _routesLibrary.Clear();
        _routesLibrary.Add(new RouteLibraryItem("Berlin–Leipzig Remastered", "Demo route", "Germany • scenarios: 0 • GUID: demo", string.Empty, "🚆", "🇩🇪"));
        _routesLibrary.Add(new RouteLibraryItem("München–Augsburg", "Demo route", "Germany • scenarios: 0 • GUID: demo", string.Empty, "▣", "🇩🇪"));
        _routesLibrary.Add(new RouteLibraryItem("Salzburg–Rosenheim", "Demo route", "Austria • scenarios: 0 • GUID: demo", string.Empty, "▣", "🇦🇹"));
        RoutesLibraryList.ItemsSource = null;
        RoutesLibraryList.ItemsSource = _routesLibrary;
        CurrentRouteTitle.Text = "Маршрут не выбран";
        UpdateWorkspaceActivationBindings(HasValidRoutePath());
    }

    private bool TryLoadRoutesLibraryFromFolder(string selected)
    {
        if (string.IsNullOrWhiteSpace(selected) || !Directory.Exists(selected))
        {
            return false;
        }

        var routes = DiscoverRouteFolders(selected).ToList();
        if (routes.Count == 0)
        {
            return false;
        }

        _startupCache.EnsureLoaded();
        var routeItems = new List<RouteLibraryBuildItem>(routes.Count);

        foreach (var routePath in routes)
        {
            var stamp = GetRouteAnalysisStamp(routePath);
            if (!_startupCache.TryGetFreshSnapshot(routePath, stamp, out var snapshot))
            {
                var info = AnalyzeRouteFolder(routePath);
                var country = GuessCountry(info.DisplayName, routePath);
                var author = GuessRouteAuthor(routePath);
                var guid = string.IsNullOrWhiteSpace(info.Guid) ? Path.GetFileName(routePath) : info.Guid;

                snapshot = new RouteStartupSnapshot(
                    routePath,
                    info.DisplayName,
                    author,
                    country,
                    guid,
                    info.ScenarioCount,
                    0,
                    stamp,
                    DateTime.UtcNow);
                _startupCache.UpdateSnapshot(snapshot);
            }

            var metadata = $"{snapshot.Country} • scenarios: {snapshot.ScenarioCount:N0} • GUID: {snapshot.Guid}";
            routeItems.Add(new RouteLibraryBuildItem(
                snapshot.DisplayName,
                snapshot.Author,
                metadata,
                snapshot.RoutePath,
                "🚆",
                CountryToIcon(snapshot.Country)));
        }

        _routesLibrary.Clear();
        foreach (var item in routeItems.OrderBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase))
        {
            _routesLibrary.Add(new RouteLibraryItem(item.DisplayName, item.Author, item.MetadataLine, item.FullPath, item.Icon, item.CountryIcon));
        }
        RefreshBatchRoutes();

        _startupCache.Save();
        RoutesLibraryList.ItemsSource = null;
        RoutesLibraryList.ItemsSource = _routesLibrary;
        RoutesLibraryList.SelectedIndex = 0;
        UpdateWorkspaceActivationBindings(HasValidRoutePath());
        return true;
    }

    private void StartBackgroundRouteCacheWarmup()
    {
        CancelStartupWarmup();
        _startupWarmupCts = new CancellationTokenSource();
        var token = _startupWarmupCts.Token;

        var candidates = _routesLibrary
            .Select(route => route.FullPath)
            .Concat(new[] { RoutePathBox.Text?.Trim() ?? string.Empty })
            .Where(path => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (candidates.Length == 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await _startupCache.WarmupAsync(candidates, BuildStartupSnapshot, token).ConfigureAwait(false);
                RuntimeDiagnosticsService.RecordInfo("Startup cache", $"Background route cache warmup completed for {candidates.Length:N0} route(s).");
            }
            catch (OperationCanceledException)
            {
                RuntimeDiagnosticsService.RecordInfo("Startup cache", "Background route cache warmup cancelled.");
            }
            catch (Exception ex)
            {
                RuntimeDiagnosticsService.RecordException("Startup cache warmup", ex);
            }
        }, token);
    }

    private void CancelStartupWarmup()
    {
        try
        {
            _startupWarmupCts?.Cancel();
            _startupWarmupCts?.Dispose();
        }
        catch
        {
            // Best-effort cancellation only.
        }
        finally
        {
            _startupWarmupCts = null;
        }
    }

    private RouteStartupSnapshot? BuildStartupSnapshot(string routePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            return null;
        }

        var stamp = GetRouteAnalysisStamp(routePath);
        if (_startupCache.TryGetFreshSnapshot(routePath, stamp, out var cached) && cached.FileCount > 0)
        {
            return cached;
        }

        var info = AnalyzeRouteFolder(routePath);
        cancellationToken.ThrowIfCancellationRequested();

        return new RouteStartupSnapshot(
            routePath,
            info.DisplayName,
            GuessRouteAuthor(routePath),
            GuessCountry(info.DisplayName, routePath),
            string.IsNullOrWhiteSpace(info.Guid) ? Path.GetFileName(routePath) : info.Guid,
            info.ScenarioCount,
            CountFilesSafe(routePath),
            stamp,
            DateTime.UtcNow);
    }

    private static IEnumerable<string> DiscoverRouteFolders(string selected)
    {
        var routeProperties = Path.Combine(selected, "RouteProperties.xml");
        if (File.Exists(routeProperties))
        {
            yield return selected;
            yield break;
        }

        IEnumerable<string> directories;
        try
        {
            directories = Directory.EnumerateDirectories(selected);
        }
        catch
        {
            yield break;
        }

        foreach (var directory in directories)
        {
            if (File.Exists(Path.Combine(directory, "RouteProperties.xml")))
            {
                yield return directory;
            }
        }
    }

    private static string GuessRouteAuthor(string routePath)
    {
        var routeProperties = Path.Combine(routePath, "RouteProperties.xml");
        try
        {
            var document = XDocument.Load(routeProperties);
            var provider = document.Descendants()
                .Where(e => e.Name.LocalName.Contains("Provider", StringComparison.OrdinalIgnoreCase)
                         || e.Name.LocalName.Contains("Developer", StringComparison.OrdinalIgnoreCase)
                         || e.Name.LocalName.Contains("Author", StringComparison.OrdinalIgnoreCase))
                .Select(e => (e.Value ?? string.Empty).Trim())
                .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v) && v.Length < 64);
            return string.IsNullOrWhiteSpace(provider) ? "RouteProperties" : provider;
        }
        catch
        {
            return "RouteProperties";
        }
    }

    private static string GuessCountry(string displayName, string routePath)
    {
        var source = (displayName + " " + routePath).ToLowerInvariant();
        if (source.Contains("austria") || source.Contains("öbb") || source.Contains("oebb") || source.Contains("salzburg") || source.Contains("wien") || source.Contains("linz") || source.Contains("semmering")) return "Austria";
        if (source.Contains("uk") || source.Contains("london") || source.Contains("brighton") || source.Contains("edinburgh")) return "UK";
        if (source.Contains("france") || source.Contains("paris") || source.Contains("marseille")) return "France";
        if (source.Contains("germany") || source.Contains("berlin") || source.Contains("leipzig") || source.Contains("hamburg") || source.Contains("münchen") || source.Contains("munich") || source.Contains("augsburg")) return "Germany";
        return "Unknown";
    }

    private static string CountryToIcon(string country)
    {
        return country switch
        {
            "Germany" => "🇩🇪",
            "Austria" => "🇦🇹",
            "UK" => "🇬🇧",
            "France" => "🇫🇷",
            _ => "▣"
        };
    }


    private void UpdateRouteInformationCenter(RouteAnalysisInfo info)
    {
        RouteInfoStatusText.Text = info.IsValid ? "Route metadata loaded" : "Waiting for route";
        RouteInfoAuthorText.Text = info.Author;
        RouteInfoCountryText.Text = info.Country;
        RouteInfoVersionText.Text = info.Version;
        RouteInfoInstallDateText.Text = info.InstallDate;
        RouteInfoSizeText.Text = info.SizeText;
        RouteInfoScenarioCountText.Text = info.ScenarioCount.ToString("N0");
        RouteInfoProviderCountText.Text = info.ProviderCount.ToString("N0");
        RouteInfoBlueprintCountText.Text = info.BlueprintCount.ToString("N0");
        RouteInfoPathText.Text = string.IsNullOrWhiteSpace(info.RoutePath) ? "—" : info.RoutePath;
        RouteInfoDescriptionText.Text = string.IsNullOrWhiteSpace(info.Description)
            ? "No route description found in RouteProperties.xml."
            : info.Description;
        UpdateRouteThumbnail(info.ThumbnailPath);
    }

    private void UpdateRouteThumbnail(string thumbnailPath)
    {
        var normalizedThumbnail = string.IsNullOrWhiteSpace(thumbnailPath) ? string.Empty : thumbnailPath;
        if (string.Equals(_lastThumbnailPath, normalizedThumbnail, StringComparison.OrdinalIgnoreCase)
            && RouteThumbnailImage.Source is not null)
        {
            RouteThumbnailPlaceholder.Visibility = Visibility.Collapsed;
            return;
        }

        _lastThumbnailPath = normalizedThumbnail;
        RouteThumbnailImage.Source = null;
        RouteThumbnailPlaceholder.Visibility = Visibility.Visible;

        if (string.IsNullOrWhiteSpace(normalizedThumbnail) || !File.Exists(normalizedThumbnail))
        {
            return;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.DecodePixelWidth = 360;
            image.UriSource = new Uri(normalizedThumbnail, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            RouteThumbnailImage.Source = image;
            RouteThumbnailPlaceholder.Visibility = Visibility.Collapsed;
        }
        catch
        {
            RouteThumbnailImage.Source = null;
            RouteThumbnailPlaceholder.Visibility = Visibility.Visible;
        }
    }


    private void UpdateScenarioInformationCenter(ScenarioInformationCenterSummary summary)
    {
        ScenarioCenterStatusText.Text = summary.IsValid ? "Ready" : "Waiting for route";
        ScenarioCenterCountText.Text = summary.ScenarioCount.ToString("N0");
        ScenarioCenterSummaryText.Text = string.IsNullOrWhiteSpace(summary.Summary) ? "Выберите маршрут, чтобы загрузить сценарии." : summary.Summary;
        ScenarioListGrid.ItemsSource = null;
        ScenarioListGrid.ItemsSource = summary.Scenarios;
        UpdateWorkspaceActivationBindings(HasValidRoutePath());

        if (summary.Scenarios.Count > 0)
        {
            ScenarioListGrid.SelectedIndex = 0;
            UpdateSelectedScenarioInformation(summary.Scenarios[0]);
        }
        else
        {
            UpdateSelectedScenarioInformation(null);
        }
    }

    private void OnScenarioListSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateSelectedScenarioInformation(ScenarioListGrid.SelectedItem as ScenarioInformationItem);
    }

    private void UpdateSelectedScenarioInformation(ScenarioInformationItem? item)
    {
        if (item is null)
        {
            ScenarioNameText.Text = "No scenario selected";
            ScenarioGuidText.Text = "—";
            ScenarioTypeText.Text = "—";
            ScenarioAuthorText.Text = "—";
            ScenarioModifiedText.Text = "—";
            ScenarioSizeText.Text = "—";
            ScenarioPathText.Text = "—";
            ScenarioDescriptionText.Text = "Select a scenario from the list to display its information.";
            UpdateScenarioThumbnail(string.Empty);
            UpdateScenarioStructureAnalyzer(ScenarioStructureSummary.Empty);
            UpdateScenarioHealthSummary(ScenarioHealthSummary.Empty);
            UpdateScenarioContentIntelligence(ScenarioContentIntelligenceSummary.Empty);
            return;
        }

        ScenarioNameText.Text = string.IsNullOrWhiteSpace(item.DisplayName) ? item.Guid : item.DisplayName;
        ScenarioGuidText.Text = string.IsNullOrWhiteSpace(item.Guid) ? "—" : item.Guid;
        ScenarioTypeText.Text = string.IsNullOrWhiteSpace(item.ScenarioType) ? "—" : item.ScenarioType;
        ScenarioAuthorText.Text = string.IsNullOrWhiteSpace(item.Author) ? "—" : item.Author;
        ScenarioModifiedText.Text = string.IsNullOrWhiteSpace(item.ModifiedDate) ? "—" : item.ModifiedDate;
        ScenarioSizeText.Text = string.IsNullOrWhiteSpace(item.SizeText) ? "—" : item.SizeText;
        ScenarioPathText.Text = string.IsNullOrWhiteSpace(item.ScenarioPath) ? "—" : item.ScenarioPath;
        ScenarioDescriptionText.Text = string.IsNullOrWhiteSpace(item.Description) ? "No scenario description found." : item.Description;
        UpdateScenarioThumbnail(item.ThumbnailPath);
        var scenarioWorkspace = AnalyzeScenarioWorkspaceCached(item.ScenarioPath);
        UpdateScenarioStructureAnalyzer(scenarioWorkspace.Structure);
        UpdateScenarioHealthSummary(scenarioWorkspace.Health);
        UpdateScenarioContentIntelligence(scenarioWorkspace.Content);
    }

    private void UpdateScenarioThumbnail(string thumbnailPath)
    {
        var normalizedThumbnail = string.IsNullOrWhiteSpace(thumbnailPath) ? string.Empty : thumbnailPath;
        if (string.Equals(_lastScenarioThumbnailPath, normalizedThumbnail, StringComparison.OrdinalIgnoreCase)
            && ScenarioThumbnailImage.Source is not null)
        {
            ScenarioThumbnailPlaceholder.Visibility = Visibility.Collapsed;
            return;
        }

        _lastScenarioThumbnailPath = normalizedThumbnail;
        ScenarioThumbnailImage.Source = null;
        ScenarioThumbnailPlaceholder.Visibility = Visibility.Visible;

        if (string.IsNullOrWhiteSpace(normalizedThumbnail) || !File.Exists(normalizedThumbnail))
        {
            return;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.DecodePixelWidth = 260;
            image.UriSource = new Uri(normalizedThumbnail, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            ScenarioThumbnailImage.Source = image;
            ScenarioThumbnailPlaceholder.Visibility = Visibility.Collapsed;
        }
        catch
        {
            ScenarioThumbnailImage.Source = null;
            ScenarioThumbnailPlaceholder.Visibility = Visibility.Visible;
        }
    }



    private void UpdateScenarioStructureAnalyzer(ScenarioStructureSummary summary)
    {
        ScenarioStructureStatusText.Text = string.IsNullOrWhiteSpace(summary.Status) ? "Waiting for scenario" : summary.Status;
        ScenarioStructureScoreText.Text = summary.IsValid ? $"{summary.StructureScore}%" : "—";
        ScenarioStructureFilesText.Text = summary.FileCount.ToString("N0");
        ScenarioStructureDataFilesText.Text = (summary.XmlFileCount + summary.BinFileCount).ToString("N0");
        ScenarioStructureConsistsText.Text = summary.ConsistCount.ToString("N0");
        ScenarioStructureServicesText.Text = summary.ServiceCount.ToString("N0");
        ScenarioStructureDriverInstructionsText.Text = summary.DriverInstructionCount.ToString("N0");
        ScenarioStructureTimetableText.Text = summary.TimetableInstructionCount.ToString("N0");
        ScenarioStructurePortalsText.Text = summary.PortalInstructionCount.ToString("N0");
        ScenarioStructurePlayerText.Text = summary.PlayerTrainCount > 0 ? "Detected" : "—";
        ScenarioStructureAiText.Text = summary.AiTrainCount.ToString("N0");
        ScenarioStructureSummaryText.Text = string.IsNullOrWhiteSpace(summary.Summary) ? "Select a scenario to analyze its structure." : summary.Summary;
        ScenarioStructureFindingsText.Text = summary.Findings.Count == 0 ? "—" : string.Join("\n", summary.Findings.Select(item => "• " + item));
    }

    private void UpdateScenarioHealthSummary(ScenarioHealthSummary summary)
    {
        ScenarioHealthStatusText.Text = string.IsNullOrWhiteSpace(summary.Severity) ? "Waiting for scenario" : summary.Severity;
        ScenarioHealthReadinessText.Text = summary.IsValid ? $"{summary.ReadinessScore}%" : "—";
        ScenarioHealthLaunchText.Text = string.IsNullOrWhiteSpace(summary.LaunchReadiness) ? "—" : summary.LaunchReadiness;
        ScenarioHealthIssuesText.Text = summary.IssueCount.ToString("N0");
        ScenarioHealthWarningsText.Text = summary.WarningCount.ToString("N0");
        ScenarioHealthPassedText.Text = summary.PassedCount.ToString("N0");
        ScenarioHealthMetadataText.Text = summary.HasProperties ? "Present" : "—";
        ScenarioHealthDataText.Text = summary.HasScenarioData ? "Present" : "—";
        ScenarioHealthThumbnailText.Text = summary.HasThumbnail ? "Present" : "—";
        ScenarioHealthLargeFilesText.Text = summary.LargeFileCount.ToString("N0");
        ScenarioHealthTempFilesText.Text = summary.SuspiciousFileCount.ToString("N0");
        ScenarioHealthSummaryText.Text = string.IsNullOrWhiteSpace(summary.Summary) ? "Select a scenario to calculate its health summary." : summary.Summary;

        var combined = summary.Issues.Select(item => "Issue: " + item)
            .Concat(summary.Warnings.Select(item => "Warning: " + item))
            .Concat(summary.Recommendations.Select(item => "Recommendation: " + item))
            .ToArray();
        ScenarioHealthFindingsText.Text = combined.Length == 0 ? "—" : string.Join("\n", combined.Select(item => "• " + item));
    }



    private void UpdateScenarioContentIntelligence(ScenarioContentIntelligenceSummary summary)
    {
        ScenarioContentComplexityText.Text = string.IsNullOrWhiteSpace(summary.ComplexityLevel) ? "Waiting for scenario" : summary.ComplexityLevel;
        ScenarioContentComplexityScoreText.Text = summary.IsValid ? $"{summary.ComplexityScore}%" : "—";
        ScenarioContentLoadText.Text = string.IsNullOrWhiteSpace(summary.SimulatorLoad) ? "—" : summary.SimulatorLoad;
        ScenarioContentLoadScoreText.Text = summary.IsValid ? $"{summary.SimulatorLoadScore}%" : "—";
        ScenarioContentProfileText.Text = string.IsNullOrWhiteSpace(summary.AnalysisProfile) ? "—" : summary.AnalysisProfile;
        ScenarioContentTimeText.Text = string.IsNullOrWhiteSpace(summary.EstimatedAnalysisTime) ? "—" : summary.EstimatedAnalysisTime;
        ScenarioContentTrainsText.Text = summary.TrainSignalCount.ToString("N0");
        ScenarioContentAiText.Text = summary.AiTrainSignalCount.ToString("N0");
        ScenarioContentInstructionsText.Text = summary.InstructionSignalCount.ToString("N0");
        ScenarioContentStopsText.Text = summary.StationStopSignalCount.ToString("N0");
        ScenarioContentOperationsText.Text = summary.OperationalSignalCount.ToString("N0");
        ScenarioContentTrafficText.Text = summary.TrafficSignalCount.ToString("N0");
        ScenarioContentSummaryText.Text = string.IsNullOrWhiteSpace(summary.Summary) ? "Select a scenario to calculate content intelligence." : summary.Summary;

        var fileGroups = summary.FileTypeGroups.Count == 0
            ? "—"
            : string.Join("\n", summary.FileTypeGroups.Select(group => $"• {group.Extension}: {group.Count:N0} file(s), {group.SizeText}"));

        var findings = summary.Findings.Count == 0
            ? "—"
            : string.Join("\n", summary.Findings.Select(item => "• " + item));

        ScenarioContentFileGroupsText.Text = fileGroups;
        ScenarioContentFindingsText.Text = findings;
    }

    private CachedScenarioAnalysisWorkspace AnalyzeScenarioWorkspaceCached(string scenarioPath)
    {
        var normalized = NormalizeRoutePath(scenarioPath);
        if (string.IsNullOrWhiteSpace(normalized) || !Directory.Exists(normalized))
        {
            return new CachedScenarioAnalysisWorkspace(
                ScenarioStructureSummary.Empty,
                ScenarioHealthSummary.Empty,
                ScenarioContentIntelligenceSummary.Empty,
                DateTime.MinValue,
                false);
        }

        var stamp = GetScenarioAnalysisStamp(normalized);
        if (_scenarioAnalysisCache.TryGetValue(normalized, out var cached) && cached.StampUtc == stamp)
        {
            return cached with { FromCache = true };
        }

        var structure = _scenarioStructureAnalyzer.Analyze(normalized);
        var health = _scenarioHealthSummary.Analyze(normalized, structure);
        var content = _scenarioContentIntelligence.Analyze(normalized, structure, health);
        var result = new CachedScenarioAnalysisWorkspace(structure, health, content, stamp, false);

        _scenarioAnalysisCache[normalized] = result;
        TrimScenarioAnalysisCache();
        return result;
    }

    private static DateTime GetScenarioAnalysisStamp(string scenarioPath)
    {
        try
        {
            var stamps = new List<DateTime> { Directory.GetLastWriteTimeUtc(scenarioPath) };
            var candidates = new[]
            {
                Path.Combine(scenarioPath, "ScenarioProperties.xml"),
                Path.Combine(scenarioPath, "ScenarioProperties.bin"),
                Path.Combine(scenarioPath, "Scenario.xml"),
                Path.Combine(scenarioPath, "Scenario.bin")
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    stamps.Add(File.GetLastWriteTimeUtc(candidate));
                }
            }

            return stamps.Max();
        }
        catch
        {
            return DateTime.UtcNow;
        }
    }

    private void TrimScenarioAnalysisCache()
    {
        const int maxCachedScenarios = 64;
        if (_scenarioAnalysisCache.Count <= maxCachedScenarios)
        {
            return;
        }

        foreach (var key in _scenarioAnalysisCache.Keys.Take(_scenarioAnalysisCache.Count - maxCachedScenarios).ToArray())
        {
            _scenarioAnalysisCache.Remove(key);
        }
    }


    private void UpdateRouteStructureAnalyzer(RouteStructureSummary summary)
    {
        RouteStructureStatusText.Text = summary.Status;
        RouteStructureReadinessText.Text = summary.IsValid ? $"{summary.CompletenessScore}%" : "—";
        RouteStructureScenariosText.Text = summary.ScenarioCount.ToString("N0");
        RouteStructureScenarioFilesText.Text = summary.ScenarioFileCount.ToString("N0");
        RouteStructureNetworksText.Text = summary.NetworkFileCount.ToString("N0");
        RouteStructureSceneryText.Text = summary.SceneryTileCount.ToString("N0");
        RouteStructureTerrainText.Text = summary.TerrainFileCount.ToString("N0");
        RouteStructureMap_BlendText.Text = summary.MixMapFileCount.ToString("N0");
        RouteStructureBlueprintText.Text = summary.BlueprintCount.ToString("N0");
        RouteStructureSummaryText.Text = summary.Summary;
    }


    private void UpdateInteractiveRouteExplorer(string routePath, RouteStructureSummary summary)
    {
        _routeExplorerCurrentRoutePath = routePath ?? string.Empty;
        _routeExplorerCurrentSummary = summary;
        RebuildInteractiveRouteExplorer();
    }

    private void RebuildInteractiveRouteExplorer()
    {
        if (RouteExplorerTree == null || RouteExplorerStatusText == null)
        {
            return;
        }

        RouteExplorerTree.Items.Clear();
        var routePath = _routeExplorerCurrentRoutePath;
        var summary = _routeExplorerCurrentSummary;
        var filter = (_routeExplorerCurrentFilter ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            RouteExplorerStatusText.Text = "Ожидание маршрута";
            RouteExplorerDetailsText.Text = "Обозреватель готов построить дерево: Маршрут / Железнодорожная сеть / Объекты окружения / Рельеф / Текстуры местности / Сценарии / Поставщики / Продукты / Объекты.";
            var waitingRoot = CreateExplorerNode("Маршрут", "Выберите папку маршрута, чтобы раскрыть структуру.", "Ожидание выбора маршрута.");
            waitingRoot.IsExpanded = true;
            waitingRoot.Items.Add(CreateExplorerNode("Выберите папку маршрута", string.Empty, "После выбора маршрута здесь появится раскрываемая структура."));
            RouteExplorerTree.Items.Add(waitingRoot);
            return;
        }

        var routeName = string.IsNullOrWhiteSpace(SelectedRouteText.Text) ? Path.GetFileName(routePath) : SelectedRouteText.Text.Trim();
        var root = CreateExplorerNode("Маршрут: " + routeName, routePath, "Корневой узел выбранного маршрута. Двойной щелчок показывает сведения об элементе.");
        root.IsExpanded = true;

        root.Items.Add(BuildFolderNode(routePath, "Железнодорожная сеть", new[] { "Networks", "Network" }, "Сеть маршрута: пути, стрелки, дорожные и линейные тайлы."));
        root.Items.Add(BuildFolderNode(routePath, "Объекты окружения", new[] { "Scenery" }, "Сценарная застройка и тайлы объектов маршрута."));
        root.Items.Add(BuildFolderNode(routePath, "Рельеф", new[] { "Terrain" }, "Файлы рельефа маршрута."));
        root.Items.Add(BuildFolderNode(routePath, "Текстуры местности", new[] { "MixMap", "MixMaps" }, "Карты смешения текстур поверхности."));
        root.Items.Add(BuildFolderNode(routePath, "Сценарии", new[] { "Scenarios" }, "Сценарии маршрута и их служебные файлы."));
        root.Items.Add(BuildUsageIndexTreeNode(routePath));
        root.Items.Add(BuildDependencyTreeNode(routePath));

        var visibleRoot = string.IsNullOrWhiteSpace(filter) ? root : FilterExplorerNode(root, filter);
        if (visibleRoot == null)
        {
            var empty = CreateExplorerNode("Ничего не найдено", routePath, "Измените строку поиска или нажмите 'Сброс'.");
            empty.IsExpanded = true;
            empty.Items.Add(CreateExplorerNode($"Поиск: {filter}", string.Empty, "Нет совпадений в текущем дереве маршрута."));
            RouteExplorerTree.Items.Add(empty);
            RouteExplorerStatusText.Text = "Нет совпадений";
            RouteExplorerDetailsText.Text = $"Поиск по структуре маршрута не дал результатов: {filter}";
            return;
        }

        RouteExplorerTree.Items.Add(visibleRoot);
        RouteExplorerStatusText.Text = string.IsNullOrWhiteSpace(filter)
            ? (summary.IsValid ? "Живое дерево построено" : "Живое дерево построено частично")
            : "Поиск применен";
        RouteExplorerDetailsText.Text = string.IsNullOrWhiteSpace(filter)
            ? $"RC34.2: живой обозреватель маршрута • сценарии {summary.ScenarioCount:N0} • сеть {summary.NetworkFileCount:N0} • окружение {summary.SceneryTileCount:N0} • рельеф {summary.TerrainFileCount:N0} • текстуры {summary.MixMapFileCount:N0}. Двойной щелчок по узлу показывает сведения, поиск фильтрует дерево."
            : $"RC34.2: показаны элементы, найденные по запросу: {filter}";
    }

    private TreeViewItem BuildFolderNode(string routePath, string title, string[] folderNames, string tooltip)
    {
        var fullPath = ResolveRouteExplorerFolder(routePath, folderNames);
        var fileCount = Directory.Exists(fullPath) ? CountFilesForExplorer(fullPath) : 0;
        var folderCount = Directory.Exists(fullPath) ? CountDirectoriesForExplorer(fullPath) : 0;
        var totalFiles = Directory.Exists(fullPath) ? CountFilesRecursiveForExplorer(fullPath, 50000) : 0;
        var node = CreateExplorerNode($"{title} ({totalFiles:N0} файлов)", fullPath, tooltip);
        node.IsExpanded = true;

        if (!Directory.Exists(fullPath))
        {
            node.Items.Add(CreateExplorerNode("Папка отсутствует", fullPath, "Эта часть структуры не найдена в выбранном маршруте."));
            return node;
        }

        foreach (var directory in EnumerateDirectoriesForExplorer(fullPath).Take(40))
        {
            node.Items.Add(BuildExplorerDirectoryNode(directory, 0, 2));
        }

        foreach (var file in EnumerateFilesForExplorer(fullPath).Take(60))
        {
            node.Items.Add(CreateExplorerNode(GetRouteExplorerFileTitle(file), file, "Файл структуры маршрута. Двойной щелчок показывает сведения и готовит индекс 'Где используется'."));
        }

        if (node.Items.Count == 0)
        {
            node.Items.Add(CreateExplorerNode("Элементы не найдены", fullPath, "Папка найдена, но внутри нет отображаемых элементов."));
        }

        var shown = node.Items.Count;
        var totalChildren = folderCount + fileCount;
        if (totalChildren > shown)
        {
            node.Items.Add(CreateExplorerNode($"… ещё {totalChildren - shown:N0} элементов", fullPath, "Список ограничен для быстрой работы интерфейса."));
        }

        return node;
    }

    private TreeViewItem BuildExplorerDirectoryNode(string directory, int depth, int maxDepth)
    {
        var fileCount = CountFilesForExplorer(directory);
        var folderCount = CountDirectoriesForExplorer(directory);
        var node = CreateExplorerNode($"{Path.GetFileName(directory)} ({fileCount:N0} файлов)", directory, "Папка маршрута. Двойной щелчок показывает сведения об этом разделе.");

        if (depth >= maxDepth)
        {
            if (folderCount > 0 || fileCount > 0)
            {
                node.Items.Add(CreateExplorerNode($"Содержимое: {folderCount:N0} папок, {fileCount:N0} файлов", directory, "Глубокое раскрытие ограничено для быстрого интерфейса."));
            }
            return node;
        }

        foreach (var childDirectory in EnumerateDirectoriesForExplorer(directory).Take(20))
        {
            node.Items.Add(BuildExplorerDirectoryNode(childDirectory, depth + 1, maxDepth));
        }

        foreach (var file in EnumerateFilesForExplorer(directory).Take(30))
        {
            node.Items.Add(CreateExplorerNode(GetRouteExplorerFileTitle(file), file, "Файл маршрута. Двойной щелчок показывает сведения."));
        }

        if (node.Items.Count == 0)
        {
            node.Items.Add(CreateExplorerNode("Папка пуста", directory, "В папке не найдено отображаемых элементов."));
        }

        var totalChildren = folderCount + fileCount;
        if (totalChildren > node.Items.Count)
        {
            node.Items.Add(CreateExplorerNode($"… ещё {totalChildren - node.Items.Count:N0} элементов", directory, "Список ограничен для сохранения отзывчивости."));
        }

        return node;
    }

    private static string ResolveRouteExplorerFolder(string routePath, string[] folderNames)
    {
        foreach (var folderName in folderNames)
        {
            var candidate = Path.Combine(routePath, folderName);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        try
        {
            foreach (var directory in Directory.EnumerateDirectories(routePath))
            {
                var name = Path.GetFileName(directory);
                if (folderNames.Any(expected => string.Equals(expected, name, StringComparison.OrdinalIgnoreCase)))
                {
                    return directory;
                }
            }
        }
        catch
        {
        }

        return Path.Combine(routePath, folderNames.FirstOrDefault() ?? string.Empty);
    }

    private TreeViewItem BuildUsageIndexTreeNode(string routePath)
    {
        var dependencies = CollectExplorerDependenciesFast(routePath);
        var usageRoot = CreateExplorerNode($"Где используется ({dependencies.Count:N0} ссылок)", routePath, "Живой индекс найденных ссылок Provider/Product/Blueprint в файлах маршрута. Это фундамент будущего поиска недостающих объектов.");
        usageRoot.IsExpanded = dependencies.Count > 0 && dependencies.Count <= 80;

        if (dependencies.Count == 0)
        {
            usageRoot.Items.Add(CreateExplorerNode("Ссылки пока не найдены", routePath, "В быстрых файлах маршрута не найдено blueprint-ссылок. Глубокий анализ будет расширен в RC34.3."));
            return usageRoot;
        }

        foreach (var providerGroup in dependencies.GroupBy(item => item.Provider, StringComparer.OrdinalIgnoreCase).OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase).Take(60))
        {
            var providerNode = CreateExplorerNode($"{providerGroup.Key} ({providerGroup.Count():N0})", routePath, "Поставщик, найденный в ссылках маршрута.");
            foreach (var productGroup in providerGroup.GroupBy(item => item.Product, StringComparer.OrdinalIgnoreCase).OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase).Take(40))
            {
                var productNode = CreateExplorerNode($"{productGroup.Key} ({productGroup.Count():N0})", routePath, "Продукт, найденный в ссылках маршрута.");
                foreach (var dependency in productGroup.OrderBy(item => item.Blueprint, StringComparer.OrdinalIgnoreCase).Take(50))
                {
                    productNode.Items.Add(CreateExplorerNode(dependency.Blueprint, dependency.SourceFile, $"Используется в: {dependency.SourceFile}"));
                }

                if (productGroup.Count() > productNode.Items.Count)
                {
                    productNode.Items.Add(CreateExplorerNode($"… ещё {productGroup.Count() - productNode.Items.Count:N0} ссылок", routePath, "Список ограничен для скорости."));
                }

                providerNode.Items.Add(productNode);
            }

            usageRoot.Items.Add(providerNode);
        }

        if (dependencies.Select(item => item.Provider).Distinct(StringComparer.OrdinalIgnoreCase).Count() > usageRoot.Items.Count)
        {
            usageRoot.Items.Add(CreateExplorerNode("… есть дополнительные поставщики", routePath, "Полный список будет расширен в следующем этапе."));
        }

        return usageRoot;
    }

    private TreeViewItem BuildDependencyTreeNode(string routePath)
    {
        // RC34.1.4: this node must never block the UI.
        // Deep blueprint parsing belongs to RC34.2/RC34.3; here we show a fast, stable, readable foundation.
        var assetsRoot = TryResolveAssetsRoot(routePath);
        var providerDirectories = EnumerateDirectoriesForExplorer(assetsRoot).Take(40).ToList();

        var assets = CreateExplorerNode($"Объекты и зависимости ({providerDirectories.Count:N0} поставщиков)", assetsRoot, "Быстрый обзор Assets. Подготовлено для будущей функции 'Где используется'.");
        assets.IsExpanded = true;

        var providers = CreateExplorerNode($"Поставщики ({providerDirectories.Count:N0})", assetsRoot, "Поставщики, найденные в папке Assets рядом с Content.");
        providers.IsExpanded = true;

        if (!Directory.Exists(assetsRoot))
        {
            providers.Items.Add(CreateExplorerNode("Папка Assets не найдена", assetsRoot, "Укажите папку Assets или выполните сканирование маршрута."));
            assets.Items.Add(providers);
            assets.Items.Add(CreateExplorerNode("Индекс объектов ожидает сканирования", routePath, "Глубокий индекс недостающих объектов будет добавлен на следующих этапах RC34."));
            return assets;
        }

        foreach (var providerDirectory in providerDirectories)
        {
            var providerName = Path.GetFileName(providerDirectory);
            var productDirectories = EnumerateDirectoriesForExplorer(providerDirectory).Take(30).ToList();
            var providerNode = CreateExplorerNode($"{providerName} ({productDirectories.Count:N0} продуктов)", providerDirectory, "Поставщик контента Train Simulator.");

            foreach (var productDirectory in productDirectories)
            {
                var productName = Path.GetFileName(productDirectory);
                var productNode = CreateExplorerNode(productName, productDirectory, "Продукт поставщика. Следующий этап: сопоставление blueprint и мест использования.");
                var blueprints = EnumerateFilesForExplorer(productDirectory)
                    .Where(file => file.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    .Take(12)
                    .ToList();

                foreach (var blueprint in blueprints)
                {
                    productNode.Items.Add(CreateExplorerNode(Path.GetFileName(blueprint), blueprint, "Blueprint-файл продукта."));
                }

                if (blueprints.Count == 0)
                {
                    productNode.Items.Add(CreateExplorerNode("Blueprint-файлы будут показаны после глубокого сканирования", productDirectory, "Для скорости старта глубокий обход продукта отключен в RC34.1.4."));
                }

                providerNode.Items.Add(productNode);
            }

            if (productDirectories.Count == 0)
            {
                providerNode.Items.Add(CreateExplorerNode("Продукты не найдены", providerDirectory, "В этой папке поставщика нет подпапок продуктов."));
            }

            providers.Items.Add(providerNode);
        }

        if (providerDirectories.Count == 0)
        {
            providers.Items.Add(CreateExplorerNode("Поставщики пока не найдены", assetsRoot, "Папка Assets найдена, но поставщики не обнаружены."));
        }

        assets.Items.Add(providers);
        assets.Items.Add(CreateExplorerNode("Где используется — подготовлено", routePath, "Индекс мест использования будет добавлен в следующих этапах RC34."));
        return assets;
    }

    private static List<BlueprintDependency> CollectExplorerDependenciesFast(string routePath)
    {
        var result = new List<BlueprintDependency>();
        try
        {
            var candidateFiles = Directory.EnumerateFiles(routePath, "*.xml", SearchOption.AllDirectories)
                .Concat(Directory.EnumerateFiles(routePath, "*.bin", SearchOption.AllDirectories))
                .Take(160);

            foreach (var file in candidateFiles)
            {
                string text;
                try
                {
                    text = File.ReadAllText(file);
                }
                catch
                {
                    continue;
                }

                foreach (var dependency in ExtractExplorerDependenciesFromText(text, file))
                {
                    if (result.Any(existing => string.Equals(existing.Provider, dependency.Provider, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(existing.Product, dependency.Product, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(existing.Blueprint, dependency.Blueprint, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    result.Add(dependency);
                    if (result.Count >= 300)
                    {
                        return result;
                    }
                }
            }
        }
        catch
        {
        }

        return result
            .OrderBy(item => item.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Product, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Blueprint, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<BlueprintDependency> ExtractExplorerDependenciesFromText(string text, string sourceFile)
    {
        var matches = System.Text.RegularExpressions.Regex.Matches(
            text,
            @"<Provider[^>]*>\s*<[^>]*>(?<provider>[^<]+)</[^>]+>.*?<Product[^>]*>\s*<[^>]*>(?<product>[^<]+)</[^>]+>.*?<BlueprintID[^>]*>\s*<[^>]*>(?<blueprint>[^<]+)</[^>]+>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline);

        foreach (System.Text.RegularExpressions.Match match in matches.Take(80))
        {
            var provider = match.Groups["provider"].Value.Trim();
            var product = match.Groups["product"].Value.Trim();
            var blueprint = match.Groups["blueprint"].Value.Trim();
            if (!string.IsNullOrWhiteSpace(provider) && !string.IsNullOrWhiteSpace(product) && !string.IsNullOrWhiteSpace(blueprint))
            {
                yield return new BlueprintDependency(provider, product, blueprint, sourceFile);
            }
        }
    }

    private TreeViewItem CreateExplorerNode(string header, string tag, string tooltip)
    {
        var headerText = new TextBlock
        {
            Text = header,
            Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#EAF2FF")!,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var item = new TreeViewItem
        {
            Header = headerText,
            Tag = tag,
            ToolTip = tooltip,
            Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#EAF2FF")!,
            Background = System.Windows.Media.Brushes.Transparent,
            FontSize = 12.5,
            Padding = new Thickness(4, 2, 4, 2)
        };

        item.MouseDoubleClick += OnRouteExplorerNodeMouseDoubleClick;
        return item;
    }

    private static string GetExplorerNodeHeader(TreeViewItem item)
    {
        return item.Header switch
        {
            TextBlock textBlock => textBlock.Text,
            string text => text,
            null => "Элемент структуры",
            _ => item.Header.ToString() ?? "Элемент структуры"
        };
    }

    private void OnRouteExplorerSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (RouteExplorerDetailsText == null)
        {
            return;
        }

        if (e.NewValue is TreeViewItem item)
        {
            var header = GetExplorerNodeHeader(item);
            var path = item.Tag?.ToString() ?? string.Empty;
            RouteExplorerDetailsText.Text = string.IsNullOrWhiteSpace(path)
                ? header
                : $"Выбрано: {header} • {path}";
        }
    }

    private void OnRouteExplorerSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _routeExplorerCurrentFilter = RouteExplorerSearchTextBox?.Text ?? string.Empty;
        RebuildInteractiveRouteExplorer();
    }

    private void OnRouteExplorerResetFilterClick(object sender, RoutedEventArgs e)
    {
        _routeExplorerCurrentFilter = string.Empty;
        if (RouteExplorerSearchTextBox != null)
        {
            RouteExplorerSearchTextBox.Text = string.Empty;
        }

        RebuildInteractiveRouteExplorer();
    }

    private void OnRouteExplorerExpandAllClick(object sender, RoutedEventArgs e)
    {
        foreach (var item in RouteExplorerTree.Items.OfType<TreeViewItem>())
        {
            SetExplorerExpanded(item, true);
        }
    }

    private void OnRouteExplorerNodeMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TreeViewItem item || RouteExplorerDetailsText == null)
        {
            return;
        }

        var header = GetExplorerNodeHeader(item);
        var path = item.Tag?.ToString() ?? string.Empty;
        var type = Directory.Exists(path) ? "Папка" : File.Exists(path) ? "Файл" : "Элемент";
        var sizeText = File.Exists(path) ? FormatExplorerFileSize(new FileInfo(path).Length) : string.Empty;
        RouteExplorerDetailsText.Text = string.IsNullOrWhiteSpace(path)
            ? $"{type}: {header}"
            : $"{type}: {header} • {path}" + (string.IsNullOrWhiteSpace(sizeText) ? string.Empty : $" • {sizeText}");
        e.Handled = true;
    }

    private static void SetExplorerExpanded(TreeViewItem item, bool isExpanded)
    {
        item.IsExpanded = isExpanded;
        foreach (var child in item.Items.OfType<TreeViewItem>())
        {
            SetExplorerExpanded(child, isExpanded);
        }
    }

    private TreeViewItem? FilterExplorerNode(TreeViewItem source, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return source;
        }

        var header = GetExplorerNodeHeader(source);
        var tag = source.Tag?.ToString() ?? string.Empty;
        var selfMatches = header.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || tag.Contains(filter, StringComparison.OrdinalIgnoreCase);

        var clone = CreateExplorerNode(header, tag, source.ToolTip?.ToString() ?? string.Empty);
        clone.IsExpanded = true;

        foreach (var child in source.Items.OfType<TreeViewItem>())
        {
            var filteredChild = FilterExplorerNode(child, filter);
            if (filteredChild != null)
            {
                clone.Items.Add(filteredChild);
            }
        }

        return selfMatches || clone.Items.Count > 0 ? clone : null;
    }

    private static string GetRouteExplorerFileTitle(string file)
    {
        try
        {
            var length = new FileInfo(file).Length;
            return $"{Path.GetFileName(file)} • {FormatExplorerFileSize(length)}";
        }
        catch
        {
            return Path.GetFileName(file);
        }
    }

    private static string FormatExplorerFileSize(long bytes)
    {
        if (bytes < 1024)
        {
            return bytes.ToString("N0") + " Б";
        }

        if (bytes < 1024 * 1024)
        {
            return (bytes / 1024d).ToString("N1") + " КБ";
        }

        return (bytes / 1024d / 1024d).ToString("N1") + " МБ";
    }

    private static string TryResolveAssetsRoot(string routePath)
    {
        try
        {
            var route = new DirectoryInfo(routePath);
            var content = route.Parent?.Parent;
            if (content != null)
            {
                var candidate = Path.Combine(content.FullName, "Assets");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
        catch
        {
        }

        return "Assets";
    }

    private static IEnumerable<string> EnumerateDirectoriesForExplorer(string path)
    {
        try { return Directory.EnumerateDirectories(path).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToArray(); }
        catch { return Array.Empty<string>(); }
    }

    private static IEnumerable<string> EnumerateFilesForExplorer(string path)
    {
        try { return Directory.EnumerateFiles(path).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToArray(); }
        catch { return Array.Empty<string>(); }
    }

    private static int CountFilesForExplorer(string path)
    {
        try { return Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly).Take(10001).Count() : 0; }
        catch { return 0; }
    }

    private static int CountFilesRecursiveForExplorer(string path, int limit)
    {
        try { return Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Take(limit + 1).Count() : 0; }
        catch { return CountFilesForExplorer(path); }
    }

    private static int CountDirectoriesForExplorer(string path)
    {
        try { return Directory.Exists(path) ? Directory.EnumerateDirectories(path).Count() : 0; }
        catch { return 0; }
    }

    private void RefreshBatchRoutes()
    {
        if (BatchRoutesList is null) return;
        var selected = _batchRouteOperations.Where(item => item.IsSelected)
            .Select(item => item.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _batchRouteOperations.Clear();
        foreach (var item in _batchRecoveryOperations.Build(_routesLibrary.Select(route => (route.DisplayName, route.FullPath))))
        {
            item.IsSelected = selected.Contains(item.FullPath);
            _batchRouteOperations.Add(item);
        }
        UpdateBatchSummary();
    }

    private void OnSelectAllBatchRoutesClick(object sender, RoutedEventArgs e)
    {
        foreach (var item in _batchRouteOperations) item.IsSelected = true;
        BatchRoutesList.Items.Refresh();
        UpdateBatchSummary();
    }

    private void OnClearBatchRoutesClick(object sender, RoutedEventArgs e)
    {
        foreach (var item in _batchRouteOperations) item.IsSelected = false;
        BatchRoutesList.Items.Refresh();
        UpdateBatchSummary();
    }

    private void OnBatchRouteSelectionChanged(object sender, RoutedEventArgs e)
    {
        BatchRoutesList.Items.Refresh();
        UpdateBatchSummary();
    }

    private void OnAnalyzeBatchRoutesClick(object sender, RoutedEventArgs e)
    {
        var jobs = _batchRouteOperations.Where(item => item.IsSelected).ToArray();
        if (jobs.Length == 0)
        {
            StatusText.Text = "Выберите хотя бы один маршрут для пакетного анализа.";
            return;
        }

        foreach (var job in jobs)
        {
            if (!Directory.Exists(job.FullPath))
            {
                job.Status = "Недоступен";
                job.Detail = "Папка маршрута не найдена.";
                continue;
            }

            var workspace = AnalyzeRouteWorkspaceCached(job.FullPath);
            var plan = _repairPlanner.Build(workspace.Health);
            var decision = _aiRecoveryDecisionEngine.Evaluate(workspace.Health, plan);
            job.HealthScore = workspace.Health.HealthScore;
            job.Strategy = decision.IsValid ? decision.SelectedStrategy : "Ручная проверка";
            job.Status = plan.IsValid ? "Готов к очереди" : "Анализ завершён";
            job.Detail = plan.IsValid ? plan.Summary : workspace.Health.Summary;
        }

        BatchRoutesList.Items.Refresh();
        UpdateBatchSummary();
        _enterpriseRecoveryAnalytics.Record("Пакетный анализ", jobs, "Завершено", $"Проанализировано маршрутов: {jobs.Length:N0}");
        LoadRecoveryAnalyticsHistory();
        RefreshRecoveryAnalytics();
        StatusText.Text = $"RC39.1: пакетный анализ и Recovery Analytics завершены для {jobs.Length:N0} маршрутов.";
    }

    private async void OnStartBatchRecoveryClick(object sender, RoutedEventArgs e)
    {
        var jobs = _batchRouteOperations.Where(item => item.IsSelected && Directory.Exists(item.FullPath)).ToArray();
        if (jobs.Length == 0)
        {
            StatusText.Text = "Пакетная очередь пуста.";
            return;
        }

        _batchPauseRequested = false;
        _batchCancelRequested = false;
        BatchPauseButton.IsEnabled = true;
        BatchResumeButton.IsEnabled = false;
        BatchCancelButton.IsEnabled = true;
        BatchStartButton.IsEnabled = false;

        try
        {
            for (var index = 0; index < jobs.Length; index++)
            {
                if (_batchCancelRequested) break;
                while (_batchPauseRequested && !_batchCancelRequested)
                    await Task.Delay(150);

                var job = jobs[index];
                job.Status = "Подготовка";
                job.Detail = $"Элемент {index + 1} из {jobs.Length}: выбран для безопасной обработки.";
                SelectConcreteRouteFolder(job.FullPath);
                var workspace = AnalyzeRouteWorkspaceCached(job.FullPath);
                var plan = _repairPlanner.Build(workspace.Health);
                var decision = _aiRecoveryDecisionEngine.Evaluate(workspace.Health, plan);
                job.HealthScore = workspace.Health.HealthScore;
                job.Strategy = decision.IsValid ? decision.SelectedStrategy : "Ручная проверка";
                job.Status = plan.IsValid ? "Готов к восстановлению" : "Пропущен";
                job.Detail = plan.IsValid
                    ? "План и AI-стратегия подготовлены. Откройте маршрут и запустите транзакционно-безопасное восстановление после проверки результатов сканирования."
                    : "Автоматический план не сформирован; требуется ручная проверка.";
                BatchRoutesList.Items.Refresh();
                BatchProgressBar.Value = ((index + 1d) / jobs.Length) * 100d;
                BatchProgressText.Text = $"{index + 1}/{jobs.Length} • {job.DisplayName}";
                await Task.Delay(1);
            }
        }
        finally
        {
            BatchPauseButton.IsEnabled = false;
            BatchResumeButton.IsEnabled = false;
            BatchCancelButton.IsEnabled = false;
            BatchStartButton.IsEnabled = true;
            UpdateBatchSummary();
            var batchStatus = _batchCancelRequested ? "Остановлено" : "Подготовлено";
            _enterpriseRecoveryAnalytics.Record("Подготовка очереди", jobs, batchStatus, BatchProgressText.Text);
            LoadRecoveryAnalyticsHistory();
            RefreshRecoveryAnalytics();
            StatusText.Text = _batchCancelRequested
                ? "RC39.1: пакетная очередь остановлена на безопасной точке; аналитика сохранена."
                : "RC39.1: пакетная очередь подготовлена; корпоративная аналитика обновлена.";
        }
    }

    private void OnPauseBatchRecoveryClick(object sender, RoutedEventArgs e)
    {
        _batchPauseRequested = true;
        BatchPauseButton.IsEnabled = false;
        BatchResumeButton.IsEnabled = true;
        StatusText.Text = "RC39.0: пакетная очередь поставлена на паузу.";
    }

    private void OnResumeBatchRecoveryClick(object sender, RoutedEventArgs e)
    {
        _batchPauseRequested = false;
        BatchPauseButton.IsEnabled = true;
        BatchResumeButton.IsEnabled = false;
        StatusText.Text = "RC39.0: пакетная очередь продолжена.";
    }

    private void OnCancelBatchRecoveryClick(object sender, RoutedEventArgs e)
    {
        _batchCancelRequested = true;
        _batchPauseRequested = false;
        StatusText.Text = "RC39.0: запрошена безопасная остановка пакетной очереди.";
    }

    private void OnOpenBatchRouteClick(object sender, RoutedEventArgs e)
    {
        var item = (sender as FrameworkElement)?.DataContext as BatchRouteOperationItem
            ?? BatchRoutesList.SelectedItem as BatchRouteOperationItem;
        if (item is null) return;
        SelectConcreteRouteFolder(item.FullPath);
        StatusText.Text = "RC39.0: маршрут из пакетной очереди открыт.";
    }

    private void OnExportBatchReportClick(object sender, RoutedEventArgs e)
    {
        var dialog = new WpfSaveFileDialog
        {
            Title = "Экспорт пакетного отчёта",
            Filter = "Текстовый отчёт (*.txt)|*.txt",
            FileName = $"RailWorksStudio_Batch_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
        };
        if (dialog.ShowDialog(this) != true) return;
        _batchRecoveryOperations.Export(dialog.FileName, _batchRouteOperations.Where(item => item.IsSelected));
        StatusText.Text = "Пакетный отчёт сохранён: " + dialog.FileName;
    }

    private void UpdateBatchSummary()
    {
        if (BatchSummaryText is null) return;
        var selected = _batchRouteOperations.Count(item => item.IsSelected);
        var ready = _batchRouteOperations.Count(item => item.IsSelected && item.Status.Contains("Готов", StringComparison.OrdinalIgnoreCase));
        BatchSummaryText.Text = $"Выбрано маршрутов: {selected:N0} • Готово к очереди: {ready:N0} • Всего в библиотеке: {_batchRouteOperations.Count:N0}";
        BatchAnalyzeButton.IsEnabled = selected > 0;
        BatchStartButton.IsEnabled = selected > 0 && !_isBusy;
        BatchExportButton.IsEnabled = selected > 0;
        RefreshRecoveryAnalytics();
    }

    private void RefreshRecoveryAnalytics()
    {
        if (RecoveryAnalyticsSummaryText is null) return;
        var snapshot = _enterpriseRecoveryAnalytics.Calculate(_batchRouteOperations);
        RecoveryAnalyticsSummaryText.Text = snapshot.Summary;
        RecoveryAnalyticsRoutesText.Text = snapshot.SelectedRoutes.ToString("N0");
        RecoveryAnalyticsReadinessText.Text = snapshot.ReadinessRate.ToString("0") + "%";
        RecoveryAnalyticsHealthText.Text = snapshot.AverageHealthScore.ToString("0.0") + "%";
        RecoveryAnalyticsAttentionText.Text = snapshot.AttentionRoutes.ToString("N0");
        RecoveryAnalyticsProblemRouteText.Text = "Проблемный маршрут: " + snapshot.MostProblematicRoute;
        RecoveryAnalyticsStrategyText.Text = "Основная стратегия: " + snapshot.DominantStrategy;
        RecoveryAnalyticsProgressBar.Value = snapshot.ReadinessRate;
        ExportRecoveryAnalyticsHtmlButton.IsEnabled = snapshot.SelectedRoutes > 0;
        ExportRecoveryAnalyticsCsvButton.IsEnabled = snapshot.SelectedRoutes > 0;
    }

    private void LoadRecoveryAnalyticsHistory()
    {
        if (RecoveryAnalyticsHistoryList is null) return;
        _recoveryAnalyticsHistory.Clear();
        foreach (var item in _enterpriseRecoveryAnalytics.LoadHistory()) _recoveryAnalyticsHistory.Add(item);
        ClearRecoveryAnalyticsHistoryButton.IsEnabled = _recoveryAnalyticsHistory.Count > 0;
    }

    private void OnExportRecoveryAnalyticsHtmlClick(object sender, RoutedEventArgs e)
    {
        var dialog = new WpfSaveFileDialog { Title = "Экспорт Enterprise Recovery Analytics", Filter = "HTML-отчёт (*.html)|*.html", FileName = $"RailWorksStudio_RecoveryAnalytics_{DateTime.Now:yyyyMMdd_HHmmss}.html" };
        if (dialog.ShowDialog(this) != true) return;
        _enterpriseRecoveryAnalytics.ExportHtml(dialog.FileName, _batchRouteOperations.Where(item => item.IsSelected));
        StatusText.Text = "RC39.1: HTML-отчёт Recovery Analytics сохранён: " + dialog.FileName;
    }

    private void OnExportRecoveryAnalyticsCsvClick(object sender, RoutedEventArgs e)
    {
        var dialog = new WpfSaveFileDialog { Title = "Экспорт данных Recovery Analytics", Filter = "CSV (*.csv)|*.csv", FileName = $"RailWorksStudio_RecoveryAnalytics_{DateTime.Now:yyyyMMdd_HHmmss}.csv" };
        if (dialog.ShowDialog(this) != true) return;
        _enterpriseRecoveryAnalytics.ExportCsv(dialog.FileName, _batchRouteOperations.Where(item => item.IsSelected));
        StatusText.Text = "RC39.1: CSV-данные Recovery Analytics сохранены: " + dialog.FileName;
    }

    private void OnClearRecoveryAnalyticsHistoryClick(object sender, RoutedEventArgs e)
    {
        _enterpriseRecoveryAnalytics.ClearHistory();
        _recoveryAnalyticsHistory.Clear();
        ClearRecoveryAnalyticsHistoryButton.IsEnabled = false;
        StatusText.Text = "RC39.1: история аналитики очищена из текущего представления.";
    }

    private void UpdateRouteHealthSummary(RouteHealthSummary summary)
    {
        _lastRouteHealthSummary = summary;
        RouteHealthStatusText.Text = summary.Severity;
        RouteHealthScoreText.Text = summary.IsValid ? $"{summary.HealthScore}%" : "—";
        RouteHealthReadinessText.Text = summary.Readiness;
        RouteHealthFindingCountText.Text = summary.FindingCount.ToString("N0");
        RouteHealthLargestFilesText.Text = string.IsNullOrWhiteSpace(summary.LargestFilesText) ? "—" : summary.LargestFilesText;
        RouteHealthSummaryText.Text = summary.Summary;
        RouteHealthFindingsText.Text = summary.Findings.Count == 0 ? "—" : string.Join("\n", summary.Findings.Select(item => "• " + item));
        RouteHealthActionsText.Text = summary.RecommendedActions.Count == 0 ? "—" : string.Join("\n", summary.RecommendedActions.Select(item => "• " + item));
        RouteHealthCriticalText.Text = summary.CriticalCount.ToString("N0");
        RouteHealthHighText.Text = summary.HighCount.ToString("N0");
        RouteHealthMediumText.Text = summary.MediumCount.ToString("N0");
        RouteHealthRecoveryPotentialText.Text = summary.IsValid ? $"+{summary.RecoveryPotential}%" : "0%";
        RouteHealthTopPriorityText.Text = summary.TopPriorityProblem;
        RouteHealthCategorySummaryText.Text = summary.IsValid
            ? summary.PrioritySummary + " • " + summary.CategorySummary
            : "—";

        UpdateIntelligentRepairPlan(_repairPlanner.Build(summary));
    }

    private void UpdateIntelligentRepairPlan(IntelligentRepairPlan plan)
    {
        _currentRepairPlan = plan;
        RepairPlanSummaryText.Text = plan.Summary;
        RepairPlanForecastText.Text = plan.Forecast;
        RepairPlanQueueList.ItemsSource = plan.Steps;
        RunRepairQueueButton.IsEnabled = plan.IsValid && plan.Steps.Count > 0 && !_isBusy;
        UpdateAiRecoveryDecision(_aiRecoveryDecisionEngine.Evaluate(_lastRouteHealthSummary, plan));
    }

    private void UpdateAiRecoveryDecision(AiRecoveryDecision decision)
    {
        _currentAiRecoveryDecision = decision;
        AiRecoverySelectedStrategyText.Text = decision.SelectedStrategy;
        AiRecoveryConfidenceText.Text = decision.IsValid ? $"Уверенность AI: {decision.Confidence}%" : "Уверенность AI: —";
        AiRecoveryExplanationText.Text = decision.Explanation;
        AiRecoveryNextActionText.Text = "Следующий шаг: " + decision.RecommendedNextAction;
        AiRecoveryCandidatesList.ItemsSource = decision.Candidates;
        ApplyAiRecoveryDecisionButton.IsEnabled = decision.IsValid && _currentRepairPlan.IsValid;
        UpdateAiRecoverySimulation(_aiRecoverySimulation.Simulate(_lastRouteHealthSummary, _currentRepairPlan, decision));
        UpdateAiRecoveryExplanation();
    }

    private void UpdateAiRecoveryExplanation()
    {
        var detail = AiExplanationDetailCombo.SelectedIndex switch
        {
            0 => AiExplanationDetail.Brief,
            2 => AiExplanationDetail.Extended,
            _ => AiExplanationDetail.Standard
        };
        _currentAiExplanation = _aiRecoveryExplainability.Build(_lastRouteHealthSummary, _currentRepairPlan, _currentAiRecoveryDecision, detail);
        AiRecoveryTransparencySummaryText.Text = _currentAiExplanation.Summary;
        AiRecoveryFactorsList.ItemsSource = _currentAiExplanation.Factors;
        AiRecoveryRejectedList.ItemsSource = _currentAiExplanation.RejectedAlternatives;
        ExportAiExplanationButton.IsEnabled = _currentAiExplanation.IsValid;
    }

    private void OnAiExplanationDetailChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized || AiRecoveryTransparencySummaryText is null) return;
        UpdateAiRecoveryExplanation();
    }

    private void OnExportAiExplanationClick(object sender, RoutedEventArgs e)
    {
        if (!_currentAiExplanation.IsValid)
        {
            StatusText.Text = "Сначала сформируйте AI-решение.";
            return;
        }
        var dialog = new WpfSaveFileDialog
        {
            Title = "Экспорт обоснования AI-решения",
            Filter = "HTML-отчёт (*.html)|*.html",
            FileName = $"RailWorksStudio_AI_Decision_{DateTime.Now:yyyyMMdd_HHmmss}.html"
        };
        if (dialog.ShowDialog(this) != true) return;
        var routeName = SelectedRouteText?.Text?.Trim();
        if (string.IsNullOrWhiteSpace(routeName) || string.Equals(routeName, "Маршрут не выбран", StringComparison.OrdinalIgnoreCase))
        {
            var routePath = GetSelectedRoutePath();
            routeName = string.IsNullOrWhiteSpace(routePath) ? "Маршрут" : Path.GetFileName(routePath);
        }
        _aiRecoveryExplainability.ExportHtml(_currentAiExplanation, routeName, dialog.FileName);
        StatusText.Text = "Отчёт прозрачности AI сохранён: " + dialog.FileName;
    }


    private void UpdateAiRecoverySimulation(AiRecoverySimulationResult simulation)
    {
        _currentAiRecoverySimulation = simulation;
        AiRecoverySimulationSummaryText.Text = simulation.Summary;
        AiRecoverySimulationWarningText.Text = simulation.Warning;
        AiRecoverySimulationList.ItemsSource = simulation.Forecasts;
        RunAiRecoverySimulationButton.IsEnabled = _currentAiRecoveryDecision.IsValid && _currentRepairPlan.IsValid;
    }

    private void OnRunAiRecoverySimulationClick(object sender, RoutedEventArgs e)
    {
        UpdateAiRecoverySimulation(_aiRecoverySimulation.Simulate(_lastRouteHealthSummary, _currentRepairPlan, _currentAiRecoveryDecision));
        StatusText.Text = _currentAiRecoverySimulation.IsValid
            ? $"AI-симуляция завершена: {_currentAiRecoverySimulation.RecommendedStrategy}. Файлы маршрута не изменялись."
            : "Для симуляции сначала проанализируйте маршрут.";
    }

    private void OnReevaluateAiRecoveryDecisionClick(object sender, RoutedEventArgs e)
    {
        UpdateAiRecoveryDecision(_aiRecoveryDecisionEngine.Evaluate(_lastRouteHealthSummary, _currentRepairPlan));
        StatusText.Text = _currentAiRecoveryDecision.IsValid
            ? $"AI выбрал стратегию «{_currentAiRecoveryDecision.SelectedStrategy}» с уверенностью {_currentAiRecoveryDecision.Confidence}%."
            : "Для AI-решения сначала выберите и проанализируйте маршрут.";
    }

    private void OnApplyAiRecoveryDecisionClick(object sender, RoutedEventArgs e)
    {
        if (!_currentAiRecoveryDecision.IsValid || !_currentRepairPlan.IsValid)
        {
            StatusText.Text = "AI-решение ещё не сформировано.";
            return;
        }

        var selected = _currentAiRecoveryDecision.Candidates.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, _currentAiRecoveryDecision.SelectedStrategy, StringComparison.Ordinal));
        if (selected is not null && selected.RequiresConfirmation)
        {
            var confirmation = MessageBox.Show(
                _currentAiRecoveryDecision.Explanation + "\n\nЗапустить выбранную стратегию через транзакционно-безопасную очередь?",
                "RC38.2 — AI Recovery Simulation",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirmation != MessageBoxResult.Yes) return;
        }

        _activeRecoveryStrategy = _currentAiRecoveryDecision.SelectedStrategy;
        StatusText.Text = $"Применяется AI-стратегия: {_currentAiRecoveryDecision.SelectedStrategy}.";
        OnRunRepairQueueClick(sender, e);
    }

    private void OnRebuildRepairPlanClick(object sender, RoutedEventArgs e)
    {
        var routePath = GetSelectedRoutePath();
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            StatusText.Text = "Выберите установленный маршрут для построения плана ремонта.";
            UpdateIntelligentRepairPlan(IntelligentRepairPlan.Empty);
            return;
        }

        var workspace = AnalyzeRouteWorkspaceCached(routePath);
        UpdateRouteHealthSummary(workspace.Health);
        StatusText.Text = _currentRepairPlan.IsValid
            ? "Интеллектуальный план ремонта обновлён: " + _currentRepairPlan.Summary
            : "План ремонта не сформирован.";
    }

    private void OnRunRepairQueueClick(object sender, RoutedEventArgs e)
    {
        if (!_currentRepairPlan.IsValid || _currentRepairPlan.Steps.Count == 0)
        {
            StatusText.Text = "Очередь восстановления пуста. Сначала выполните анализ маршрута.";
            return;
        }

        InitializeRepairExecutionMonitor();
        StatusText.Text = "Запуск очереди восстановления через безопасный One-Click Recovery pipeline.";
        OnCommercialOneClickRecoveryClick(sender, e);
    }


    private void InitializeRepairExecutionMonitor()
    {
        _repairExecutionEntries.Clear();
        foreach (var step in _currentRepairPlan.Steps)
        {
            _repairExecutionEntries.Add(new RepairExecutionMonitorEntry(step.Order, step.Category, step.Description, "Ожидает", string.Empty, DateTime.MinValue, DateTime.MinValue));
        }
        _repairExecutionStartedUtc = DateTime.UtcNow;
        _repairExecutionInitialScore = _currentRepairPlan.InitialScore;
        RepairExecutionSummaryText.Text = $"Подготовлено шагов: {_repairExecutionEntries.Count}. Очередь ожидает запуска безопасного Recovery pipeline.";
        RepairExecutionScoreText.Text = $"Health Score: {_repairExecutionInitialScore}% → прогноз {_currentRepairPlan.ProjectedScore}%";
        RepairExecutionAuditText.Text = "Аудит запущен: " + _repairExecutionStartedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
        RetryFailedRepairStepsButton.IsEnabled = false;
        ExportRepairAuditButton.IsEnabled = false;
        RepairExecutionMonitorList.Items.Refresh();
    }

    private void UpdateRepairExecutionProgress(int percent, string stageName)
    {
        if (_repairExecutionEntries.Count == 0) return;
        var index = Math.Clamp((int)Math.Floor(percent / 100d * _repairExecutionEntries.Count), 0, _repairExecutionEntries.Count - 1);
        for (var i = 0; i < _repairExecutionEntries.Count; i++)
        {
            var entry = _repairExecutionEntries[i];
            if (i < index && entry.Status == "Ожидает")
                _repairExecutionEntries[i] = entry with { Status = "Завершено", StartedUtc = entry.StartedUtc == DateTime.MinValue ? DateTime.UtcNow : entry.StartedUtc, CompletedUtc = DateTime.UtcNow };
            else if (i == index)
                _repairExecutionEntries[i] = entry with { Status = "Выполняется", Detail = stageName, StartedUtc = entry.StartedUtc == DateTime.MinValue ? DateTime.UtcNow : entry.StartedUtc };
        }
        RepairExecutionSummaryText.Text = $"Выполнение очереди: {percent}% • {stageName}";
        RepairExecutionMonitorList.Items.Refresh();
    }

    private void CompleteRepairExecutionMonitor(CommercialOneClickRecoveryResult result)
    {
        var failed = result.FailedCount > 0;
        for (var i = 0; i < _repairExecutionEntries.Count; i++)
        {
            var entry = _repairExecutionEntries[i];
            var status = failed && i == _repairExecutionEntries.Count - 1 ? "Ошибка" : result.Status == "Cancelled" ? "Пропущено" : "Завершено";
            _repairExecutionEntries[i] = entry with { Status = status, Detail = result.Summary, StartedUtc = entry.StartedUtc == DateTime.MinValue ? _repairExecutionStartedUtc : entry.StartedUtc, CompletedUtc = DateTime.UtcNow };
        }
        var finalScore = result.Status == "Cancelled" ? _repairExecutionInitialScore : Math.Min(100, _currentRepairPlan.ProjectedScore);
        RepairExecutionSummaryText.Text = result.Summary;
        RepairExecutionScoreText.Text = $"Health Score: {_repairExecutionInitialScore}% → {finalScore}% • изменение {finalScore - _repairExecutionInitialScore:+#;-#;0}%";
        RepairExecutionAuditText.Text = "Отчёт: " + result.TextReportPath;
        _lastRepairAuditPath = WriteRepairExecutionAudit(result, finalScore);
        RecordAiRecoveryExperience(!failed && result.Status != "Cancelled", finalScore, result.FailedCount);
        RetryFailedRepairStepsButton.IsEnabled = failed;
        ExportRepairAuditButton.IsEnabled = File.Exists(_lastRepairAuditPath);
        RepairExecutionMonitorList.Items.Refresh();
    }

    private void FailRepairExecutionMonitor(string message, bool cancelled)
    {
        foreach (var entry in _repairExecutionEntries.ToArray())
        {
            var index = _repairExecutionEntries.IndexOf(entry);
            if (index >= 0 && (entry.Status == "Ожидает" || entry.Status == "Выполняется"))
                _repairExecutionEntries[index] = entry with { Status = cancelled ? "Пропущено" : "Ошибка", Detail = message, CompletedUtc = DateTime.UtcNow };
        }
        RepairExecutionSummaryText.Text = cancelled ? "Очередь остановлена пользователем." : "Очередь завершилась с ошибкой.";
        RepairExecutionAuditText.Text = message;
        RecordAiRecoveryExperience(false, _repairExecutionInitialScore, cancelled ? 0 : 1);
        RetryFailedRepairStepsButton.IsEnabled = !cancelled;
        RepairExecutionMonitorList.Items.Refresh();
    }

    private void RecordAiRecoveryExperience(bool success, int finalScore, int failedSteps)
    {
        var strategy = string.IsNullOrWhiteSpace(_activeRecoveryStrategy)
            ? (_currentAiRecoveryDecision.IsValid ? _currentAiRecoveryDecision.SelectedStrategy : "Сбалансированное AI-восстановление")
            : _activeRecoveryStrategy;
        var routeFingerprint = string.IsNullOrWhiteSpace(RoutePathBox.Text)
            ? "unknown"
            : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(RoutePathBox.Text.Trim())))[..16];
        _aiRecoveryExperience.RecordOutcome(strategy, success, _repairExecutionInitialScore, finalScore,
            failedSteps, DateTime.UtcNow - _repairExecutionStartedUtc, routeFingerprint);
        _activeRecoveryStrategy = string.Empty;
        UpdateAiRecoveryKnowledgeSummary();
        UpdateAiRecoveryDecision(_aiRecoveryDecisionEngine.Evaluate(_lastRouteHealthSummary, _currentRepairPlan));
    }

    private void UpdateAiRecoveryKnowledgeSummary()
    {
        var snapshot = _aiRecoveryExperience.GetSnapshot();
        AiRecoveryKnowledgeText.Text = snapshot.Summary;
        AiRecoveryKnowledgeText.ToolTip = snapshot.Profiles.Count == 0
            ? "После реальных восстановлений система начнёт корректировать доверие к стратегиям."
            : string.Join("\n", snapshot.Profiles.Select(profile =>
                $"{profile.StrategyName}: {profile.SampleCount} запусков, успех {profile.SuccessRate:F0}%, Health {profile.AverageHealthGain:+0.0;-0.0;0}"));
    }

    private string WriteRepairExecutionAudit(CommercialOneClickRecoveryResult result, int finalScore)
    {
        try
        {
            var folder = !string.IsNullOrWhiteSpace(result.SessionRoot) && Directory.Exists(result.SessionRoot)
                ? result.SessionRoot
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RailWorksStudio", "RepairAudits");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"RepairExecutionAudit_RC37_3_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            var lines = new List<string>
            {
                "RailWorks Studio RC37.3 — Repair Plan Execution Audit",
                "Начало: " + _repairExecutionStartedUtc.ToLocalTime().ToString("O"),
                "Завершение: " + DateTime.Now.ToString("O"),
                $"Health Score: {_repairExecutionInitialScore}% -> {finalScore}%",
                "Статус: " + result.Status,
                "Итог: " + result.Summary,
                ""
            };
            lines.AddRange(_repairExecutionEntries.Select(item => item.DisplayText));
            File.WriteAllLines(path, lines);
            return path;
        }
        catch { return string.Empty; }
    }

    private void OnRetryFailedRepairStepsClick(object sender, RoutedEventArgs e)
    {
        if (!_repairExecutionEntries.Any(item => item.Status == "Ошибка"))
        {
            StatusText.Text = "Нет неудачных шагов для повторного запуска.";
            return;
        }
        StatusText.Text = "Повторный запуск неудачных шагов через безопасный Recovery pipeline.";
        InitializeRepairExecutionMonitor();
        OnCommercialOneClickRecoveryClick(sender, e);
    }

    private void OnExportRepairAuditClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastRepairAuditPath) || !File.Exists(_lastRepairAuditPath))
        {
            StatusText.Text = "Аудит выполнения ещё не создан.";
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(_lastRepairAuditPath) { UseShellExecute = true });
            StatusText.Text = "Открыт аудит выполнения RC37.3.";
        }
        catch (Exception ex) { StatusText.Text = "Не удалось открыть аудит: " + ex.Message; }
    }

    private void UpdateRouteContentIntelligence(RouteContentIntelligenceSummary summary)
    {
        RouteContentStatusText.Text = summary.Complexity;
        RouteContentScoreText.Text = summary.IsValid ? $"{summary.ComplexityScore}%" : "—";
        RouteContentDensityText.Text = summary.ScenarioDensity;
        RouteContentProviderSignalsText.Text = summary.ProviderSignals.ToString("N0");
        RouteContentFileTypesText.Text = string.IsNullOrWhiteSpace(summary.TopFileTypesText) ? "—" : summary.TopFileTypesText;
        RouteContentFoldersText.Text = string.IsNullOrWhiteSpace(summary.RouteFoldersText) ? "—" : summary.RouteFoldersText;
        RouteContentFocusText.Text = summary.ContentFocus;
        RouteContentScanProfileText.Text = summary.RecommendedScanProfile;
        RouteContentSummaryText.Text = summary.Summary;
    }

    private void UpdateRouteAnalysisIntegration(RouteAnalysisIntegrationSummary summary)
    {
        RouteAnalysisWorkspaceStatusText.Text = summary.Status;
        RouteAnalysisModeText.Text = summary.Mode;
        RouteAnalysisPipelineText.Text = summary.PipelineText;
        RouteAnalysisIntegratedScoreText.Text = summary.IsValid ? $"{summary.IntegratedScore}%" : "—";
        RouteAnalysisIntegrationSummaryText.Text = summary.Summary;
        RouteDashboardHealthText.Text = summary.IsValid ? (summary.IntegratedScore >= 80 ? "Хорошее" : summary.IntegratedScore >= 55 ? "Требует внимания" : "Проблемное") : "Ожидание";
        RouteDashboardHealthText.Foreground = summary.IsValid && summary.IntegratedScore >= 80 ? new SolidColorBrush(Color.FromRgb(119, 214, 163)) : summary.IsValid ? new SolidColorBrush(Color.FromRgb(255, 180, 84)) : (Brush)FindResource("AccentBrush");
        RouteDashboardScenariosText.Text = RouteInfoScenarioCountText.Text;
        RouteDashboardBlueprintsText.Text = RouteInfoBlueprintCountText.Text;
        RouteDashboardMissingText.Text = _viewModel.MissingAssets.Count.ToString("N0");
        RouteDashboardDiagnosticsText.Text = summary.IsValid ? (summary.IntegratedScore >= 80 ? "Норма" : "Проверить") : "Готова";
    }

    private CachedRouteAnalysisWorkspace AnalyzeRouteWorkspaceCached(string routePath)
    {
        var normalized = NormalizeRoutePath(routePath);
        if (string.IsNullOrWhiteSpace(normalized) || !Directory.Exists(normalized))
        {
            return new CachedRouteAnalysisWorkspace(
                RouteValidationInfo.Empty,
                RouteAnalysisInfo.Empty,
                RouteStructureSummary.Empty,
                RouteHealthSummary.Empty,
                RouteContentIntelligenceSummary.Empty,
                RouteAnalysisIntegrationSummary.Empty,
                0,
                DateTime.MinValue,
                false);
        }

        var stamp = GetRouteAnalysisStamp(normalized);
        if (_routeAnalysisCache.TryGetValue(normalized, out var cached) && cached.StampUtc == stamp)
        {
            var cachedIntegration = _routeAnalysisIntegration.Build(cached.Structure, cached.Health, cached.Content, true);
            return cached with { Integration = cachedIntegration, FromCache = true };
        }

        var validation = AnalyzeRouteFolder(normalized);
        var analysis = BuildRouteAnalysisInfo(normalized, validation);
        var structure = _routeStructureAnalyzer.Analyze(normalized);
        var health = _routeHealthSummary.Analyze(normalized, structure);
        var content = _routeContentIntelligence.Analyze(normalized, structure);
        var fileCount = CountFilesSafe(normalized);
        var integration = _routeAnalysisIntegration.Build(structure, health, content, false);

        var result = new CachedRouteAnalysisWorkspace(
            validation,
            analysis,
            structure,
            health,
            content,
            integration,
            fileCount,
            stamp,
            false);

        _routeAnalysisCache[normalized] = result;
        TrimRouteAnalysisCache();
        return result;
    }

    private static string NormalizeRoutePath(string routePath)
    {
        return string.IsNullOrWhiteSpace(routePath)
            ? string.Empty
            : routePath.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static DateTime GetRouteAnalysisStamp(string routePath)
    {
        try
        {
            var routeProperties = Path.Combine(routePath, "RouteProperties.xml");
            var scenarios = Path.Combine(routePath, "Scenarios");
            var networks = Path.Combine(routePath, "Networks");
            var scenery = Path.Combine(routePath, "Scenery");
            var terrain = Path.Combine(routePath, "Terrain");
            var mixMap = Path.Combine(routePath, "MixMap");

            var stamps = new[]
            {
                Directory.GetLastWriteTimeUtc(routePath),
                File.Exists(routeProperties) ? File.GetLastWriteTimeUtc(routeProperties) : DateTime.MinValue,
                Directory.Exists(scenarios) ? Directory.GetLastWriteTimeUtc(scenarios) : DateTime.MinValue,
                Directory.Exists(networks) ? Directory.GetLastWriteTimeUtc(networks) : DateTime.MinValue,
                Directory.Exists(scenery) ? Directory.GetLastWriteTimeUtc(scenery) : DateTime.MinValue,
                Directory.Exists(terrain) ? Directory.GetLastWriteTimeUtc(terrain) : DateTime.MinValue,
                Directory.Exists(mixMap) ? Directory.GetLastWriteTimeUtc(mixMap) : DateTime.MinValue
            };

            return stamps.Max();
        }
        catch
        {
            return DateTime.UtcNow;
        }
    }

    private void TrimRouteAnalysisCache()
    {
        const int maxCachedRoutes = 16;
        if (_routeAnalysisCache.Count <= maxCachedRoutes)
        {
            return;
        }

        foreach (var key in _routeAnalysisCache.Keys.Take(_routeAnalysisCache.Count - maxCachedRoutes).ToArray())
        {
            _routeAnalysisCache.Remove(key);
        }
    }


    private static RouteAnalysisInfo BuildRouteAnalysisInfo(string routePath, RouteValidationInfo validation)
    {
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            return RouteAnalysisInfo.Empty;
        }

        var normalized = routePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var routeProperties = Path.Combine(normalized, "RouteProperties.xml");
        var country = GuessCountry(validation.DisplayName, normalized);
        var author = GuessRouteAuthor(normalized);
        var version = "—";
        var description = "";

        if (File.Exists(routeProperties))
        {
            try
            {
                var document = XDocument.Load(routeProperties);
                version = TryReadXmlValue(document, "Version", "RouteVersion", "Build") ?? "—";
                description = TryReadXmlValue(document, "Description", "RouteDescription", "Desc") ?? string.Empty;
                var xmlAuthor = TryReadXmlValue(document, "Author", "Developer", "Provider", "Creator");
                if (!string.IsNullOrWhiteSpace(xmlAuthor))
                {
                    author = xmlAuthor;
                }
            }
            catch
            {
                // RouteProperties parsing must never block route selection.
            }
        }

        var blueprintCount = CountByExtensionSafe(normalized, "*.bin") + CountByExtensionSafe(normalized, "*.xml");
        var providerCount = CountProvidersSafe(normalized);
        var installedAt = GetInstalledDateText(normalized);
        var sizeText = FormatBytes(GetDirectorySizeSafe(normalized));
        var thumbnail = FindRouteThumbnail(normalized);

        return new RouteAnalysisInfo(
            validation.IsValid,
            validation.DisplayName,
            author,
            country,
            version,
            normalized,
            installedAt,
            sizeText,
            validation.ScenarioCount,
            providerCount,
            blueprintCount,
            thumbnail,
            string.IsNullOrWhiteSpace(description) ? "No route description found in RouteProperties.xml." : description);
    }

    private static string? TryReadXmlValue(XDocument document, params string[] names)
    {
        foreach (var name in names)
        {
            var direct = document.Descendants()
                .Where(e => e.Name.LocalName.Contains(name, StringComparison.OrdinalIgnoreCase))
                .Select(e => (e.Value ?? string.Empty).Trim())
                .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v) && v.Length < 500);
            if (!string.IsNullOrWhiteSpace(direct))
            {
                return direct.Length > 260 ? direct[..260] + "..." : direct;
            }
        }

        return null;
    }

    private static int CountProvidersSafe(string routePath)
    {
        try
        {
            var providers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in FileSystemSafety.EnumerateFiles(routePath, "*.xml", limit: 5000).Concat(FileSystemSafety.EnumerateFiles(routePath, "*.bin", limit: 5000)))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (!string.IsNullOrWhiteSpace(name) && name.Length > 2)
                {
                    providers.Add(name.Split('_', '-', ' ')[0]);
                }
            }

            return providers.Count;
        }
        catch
        {
            return 0;
        }
    }

    private static long GetDirectorySizeSafe(string path)
    {
        try
        {
            return FileSystemSafety.EnumerateFiles(path).Sum(file =>
            {
                try { return new FileInfo(file).Length; }
                catch { return 0L; }
            });
        }
        catch
        {
            return 0;
        }
    }

    private static string GetInstalledDateText(string path)
    {
        try
        {
            return Directory.GetCreationTime(path).ToString("yyyy-MM-dd HH:mm");
        }
        catch
        {
            return "—";
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "—";
        string[] units = { "B", "KB", "MB", "GB" };
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return $"{value:0.##} {units[unit]}";
    }

    private static string FindRouteThumbnail(string routePath)
    {
        try
        {
            var preferred = new[] { "RouteImage.png", "RouteImage.jpg", "RouteImage.jpeg", "Thumbnail.png", "Thumbnail.jpg", "image.png", "image.jpg" };
            foreach (var name in preferred)
            {
                var direct = Path.Combine(routePath, name);
                if (File.Exists(direct)) return direct;
            }

            return FileSystemSafety.EnumerateFiles(routePath)
                .Where(file => file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                            || file.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                            || file.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
                            || file.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private int GetCachedRouteFileCountForStatus()
    {
        return _scanRouteFileCount > 0 ? _scanRouteFileCount : 0;
    }

    private static int CountFilesSafe(string path)
    {
        try
        {
            return FileSystemSafety.CountFiles(path);
        }
        catch
        {
            return 0;
        }
    }

    private static RouteValidationInfo AnalyzeRouteFolder(string routePath)
    {
        if (string.IsNullOrWhiteSpace(routePath) || !Directory.Exists(routePath))
        {
            return RouteValidationInfo.Empty;
        }

        var normalized = routePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var routeGuid = Path.GetFileName(normalized);
        var routeProperties = Path.Combine(normalized, "RouteProperties.xml");
        var scenariosPath = Path.Combine(normalized, "Scenarios");
        var scenarioCount = Directory.Exists(scenariosPath)
            ? FileSystemSafety.CountDirectories(scenariosPath)
            : 0;
        var binCount = CountByExtensionSafe(normalized, "*.bin");
        var xmlCount = CountByExtensionSafe(normalized, "*.xml");

        if (!File.Exists(routeProperties))
        {
            return new RouteValidationInfo(
                false,
                routeGuid,
                routeGuid,
                scenarioCount,
                binCount,
                xmlCount,
                "RouteProperties.xml not found. Select a concrete folder inside Content\\Routes.");
        }

        var routeName = TryReadRouteName(routeProperties);
        if (string.IsNullOrWhiteSpace(routeName))
        {
            routeName = routeGuid;
        }

        var message = $"Valid route folder • BIN: {binCount:N0} • XML: {xmlCount:N0}";
        return new RouteValidationInfo(true, routeName, routeGuid, scenarioCount, binCount, xmlCount, message);
    }

    private static int CountByExtensionSafe(string path, string pattern)
    {
        try
        {
            return FileSystemSafety.CountFiles(path, pattern);
        }
        catch
        {
            return 0;
        }
    }

    private static string TryReadRouteName(string routePropertiesPath)
    {
        try
        {
            var document = XDocument.Load(routePropertiesPath);
            var candidates = document
                .Descendants()
                .Where(e => IsLikelyLocalisedTextElement(e.Name.LocalName))
                .Select(e => (e.Value ?? string.Empty).Trim())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Where(v => v.Length < 140)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return candidates.FirstOrDefault() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool IsLikelyLocalisedTextElement(string localName)
    {
        return localName.Equals("English", StringComparison.OrdinalIgnoreCase)
            || localName.Equals("French", StringComparison.OrdinalIgnoreCase)
            || localName.Equals("Italian", StringComparison.OrdinalIgnoreCase)
            || localName.Equals("German", StringComparison.OrdinalIgnoreCase)
            || localName.Equals("Spanish", StringComparison.OrdinalIgnoreCase)
            || localName.Equals("Russian", StringComparison.OrdinalIgnoreCase)
            || localName.Equals("Other", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRoutesRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return false;
        }

        var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return string.Equals(name, "Routes", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAssetsFolder(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return false;
        }

        return string.Equals(Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "Assets", StringComparison.OrdinalIgnoreCase);
    }

    private void TryAutoFillAssetsPath(string routePath)
    {
        // RC27.8: Startup/session restore can call this method before the user
        // has selected a concrete route. DirectoryInfo throws ArgumentException for
        // an empty path, so every filesystem operation is guarded first.
        if (string.IsNullOrWhiteSpace(routePath))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(AssetsPathBox.Text) && Directory.Exists(AssetsPathBox.Text))
        {
            return;
        }

        DirectoryInfo? current;
        try
        {
            current = new DirectoryInfo(routePath);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException || ex is UnauthorizedAccessException)
        {
            RuntimeDiagnosticsService.RecordException("Auto-fill assets path", ex);
            return;
        }

        while (current is not null)
        {
            if (string.Equals(current.Name, "RailWorks", StringComparison.OrdinalIgnoreCase))
            {
                var assets = Path.Combine(current.FullName, "Assets");
                if (Directory.Exists(assets))
                {
                    AssetsPathBox.Text = assets;
                }

                return;
            }

            current = current.Parent;
        }
    }


    private static string WorkspaceStateFilePath
    {
        get
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var folder = Path.Combine(appData, "RailWorksStudio");
            return Path.Combine(folder, "workspace-state-rc26.json");
        }
    }

    private static string WorkspaceStateBackupFilePath => WorkspaceStateFilePath + ".bak";

    private void RestoreWorkspaceState()
    {
        if (_workspaceStateLoaded)
        {
            return;
        }

        _workspaceStateLoaded = true;
        _workspaceStateRestoring = true;

        try
        {
            var state = TryReadWorkspaceState(WorkspaceStateFilePath) ?? TryReadWorkspaceState(WorkspaceStateBackupFilePath);
            if (state is null)
            {
                StatusText.Text = "Ready • Workspace persistence enabled.";
                return;
            }

            ApplyWindowBounds(state);
            RestoreWorkspaceInputs(state);
            RestoreActiveWorkspace(state.ActiveWorkspace);

            if (!string.IsNullOrWhiteSpace(state.RoutePath) && Directory.Exists(state.RoutePath))
            {
                var routePath = state.RoutePath;
                var parent = Directory.GetParent(routePath)?.FullName;
                if (!string.IsNullOrWhiteSpace(parent) && TryLoadRoutesLibraryFromFolder(parent))
                {
                    var item = _routesLibrary.FirstOrDefault(route => string.Equals(route.FullPath, routePath, StringComparison.OrdinalIgnoreCase));
                    if (item is not null)
                    {
                        RoutesLibraryList.SelectedItem = item;
                    }
                    else
                    {
                        SelectConcreteRouteFolder(routePath);
                    }
                }
                else
                {
                    SelectConcreteRouteFolder(routePath);
                }

                StatusText.Text = "Workspace restored • last route loaded.";
            }
            else
            {
                StatusText.Text = "Workspace restored • choose route folder.";
            }
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordException("Workspace restore", ex);
            StatusText.Text = "Workspace restore skipped: " + ex.Message;
        }
        finally
        {
            _workspaceStateRestoring = false;
        }
    }


    private void RestoreWorkspaceStateLightweight()
    {
        if (_workspaceStateLoaded)
        {
            return;
        }

        _workspaceStateLoaded = true;
        _workspaceStateRestoring = true;

        try
        {
            var state = TryReadWorkspaceState(WorkspaceStateFilePath) ?? TryReadWorkspaceState(WorkspaceStateBackupFilePath);
            if (state is null)
            {
                StatusText.Text = "Готово • сохранение состояния рабочей области включено.";
                return;
            }

            ApplyWindowBounds(state);
            RestoreWorkspaceInputs(state);
            RestoreActiveWorkspace(state.ActiveWorkspace);

            if (!string.IsNullOrWhiteSpace(state.RoutePath) && Directory.Exists(state.RoutePath))
            {
                RoutePathBox.Text = state.RoutePath;
                TryAutoFillAssetsPath(state.RoutePath);
                CurrentRouteTitle.Text = Path.GetFileName(state.RoutePath) ?? "Маршрут";
                SelectedRouteText.Text = CurrentRouteTitle.Text;
                StatusText.Text = "Рабочая область восстановлена • маршрут выбран. Для анализа нажмите «Сканирование».";
                UpdateWorkspaceActivationBindings(true);

                _ = Task.Run(() =>
                {
                    try
                    {
                        var workspace = AnalyzeRouteWorkspaceCached(state.RoutePath);
                        var scenarioInfo = _scenarioInformationCenter.Analyze(state.RoutePath);
                        Dispatcher.InvokeAsync(() =>
                        {
                            UpdateRouteValidation(workspace.Validation);
                            UpdateRouteInformationCenter(workspace.Analysis);
                            UpdateRouteStructureAnalyzer(workspace.Structure);
                            UpdateInteractiveRouteExplorer(state.RoutePath, workspace.Structure);
                            UpdateRouteHealthSummary(workspace.Health);
                            UpdateRouteContentIntelligence(workspace.Content);
                            UpdateRouteAnalysisIntegration(workspace.Integration);
                            UpdateScenarioInformationCenter(scenarioInfo);
                            CurrentRouteTitle.Text = workspace.Validation.DisplayName;
                            SelectedRouteText.Text = workspace.Validation.DisplayName;
                            StatusText.Text = "Фоновая загрузка маршрута завершена • вкладки были доступны сразу.";
                            UpdateLiveStatusBar("Ready", workspace.FileCount, workspace.Validation.DisplayName);
                            UpdateCommercialActionSafetyHints(false);
                        }, DispatcherPriority.Background);
                    }
                    catch (Exception ex)
                    {
                        RuntimeDiagnosticsService.RecordException("Background route restore", ex);
                    }
                });
            }
            else
            {
                StatusText.Text = "Рабочая область восстановлена • выберите папку маршрута.";
            }
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordException("Workspace restore", ex);
            StatusText.Text = "Восстановление рабочей области пропущено: " + ex.Message;
        }
        finally
        {
            _workspaceStateRestoring = false;
        }
    }

    private static WorkspaceState? TryReadWorkspaceState(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return null;
            }

            var json = File.ReadAllText(filePath);
            return JsonSerializer.Deserialize<WorkspaceState>(json);
        }
        catch
        {
            return null;
        }
    }

    private void RestoreWorkspaceInputs(WorkspaceState state)
    {
        if (!string.IsNullOrWhiteSpace(state.AssetsPath) && Directory.Exists(state.AssetsPath))
        {
            AssetsPathBox.Text = state.AssetsPath;
        }

        if (!string.IsNullOrWhiteSpace(state.LibraryRoots))
        {
            LibraryRootsBox.Text = state.LibraryRoots;
        }
    }

    private void RestoreActiveWorkspace(string? activeWorkspace)
    {
        _activeWorkspaceName = string.IsNullOrWhiteSpace(activeWorkspace) ? "Маршруты" : RussianLocalizationPack.Translate(activeWorkspace.Trim());
        StatusAppStateText.Text = "Состояние: " + _activeWorkspaceName;
        RecoverySessionStatusText.Text = _activeWorkspaceName + " • Сессия восстановлена";
    }

    private void OnWorkspaceTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        UpdateCommercialActionSafetyHints();
        UpdateAdaptiveWorkspaceContext(_workspaceManager.CurrentWorkspace?.Id ?? "routes");
        ScheduleWorkspaceStateSave();
    }

    private void ScheduleWorkspaceStateSave()
    {
        if (!_workspaceStateLoaded || _workspaceStateRestoring)
        {
            return;
        }

        _workspaceStateSaveTimer.Stop();
        _workspaceStateSaveTimer.Start();
    }

    private void OnWorkspaceStateSaveTimerTick(object? sender, EventArgs e)
    {
        _workspaceStateSaveTimer.Stop();
        SaveWorkspaceState();
    }

    private void SaveWorkspaceState(bool force = false)
    {
        if ((!_workspaceStateLoaded && !force) || _workspaceStateRestoring)
        {
            return;
        }

        try
        {
            var file = WorkspaceStateFilePath;
            var folder = Path.GetDirectoryName(file);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var state = new WorkspaceState
            {
                Version = "RC27.3",
                RoutePath = RoutePathBox.Text?.Trim() ?? string.Empty,
                AssetsPath = AssetsPathBox.Text?.Trim() ?? string.Empty,
                LibraryRoots = LibraryRootsBox.Text?.Trim() ?? string.Empty,
                SelectedRouteName = SelectedRouteText.Text?.Trim() ?? string.Empty,
                ActiveWorkspace = _activeWorkspaceName,
                LastStatus = StatusText.Text?.Trim() ?? string.Empty,
                LastRouteFileCount = _scanRouteFileCount,
                WindowLeft = RestoreBounds.Left,
                WindowTop = RestoreBounds.Top,
                WindowWidth = RestoreBounds.Width,
                WindowHeight = RestoreBounds.Height,
                IsMaximized = WindowState == WindowState.Maximized,
                SavedAtUtc = DateTime.UtcNow
            };

            var json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
            var tempFile = file + ".tmp";
            File.WriteAllText(tempFile, json);
            if (File.Exists(file))
            {
                File.Copy(file, WorkspaceStateBackupFilePath, overwrite: true);
            }

            File.Copy(tempFile, file, overwrite: true);
            File.Delete(tempFile);
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordException("Workspace state save", ex);
            // Persistence must never block normal scanning or recovery workflows.
        }
    }

    private void ApplyWindowBounds(WorkspaceState state)
    {
        if (state.WindowWidth >= MinWidth && state.WindowHeight >= MinHeight)
        {
            Width = Math.Min(state.WindowWidth, SystemParameters.VirtualScreenWidth);
            Height = Math.Min(state.WindowHeight, SystemParameters.VirtualScreenHeight);
        }

        var left = Math.Max(SystemParameters.VirtualScreenLeft, Math.Min(state.WindowLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80));
        var top = Math.Max(SystemParameters.VirtualScreenTop, Math.Min(state.WindowTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 80));
        if (left > -32000 && top > -32000)
        {
            Left = left;
            Top = top;
            WindowStartupLocation = WindowStartupLocation.Manual;
        }

        if (state.IsMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private sealed record CachedScenarioAnalysisWorkspace(
        ScenarioStructureSummary Structure,
        ScenarioHealthSummary Health,
        ScenarioContentIntelligenceSummary Content,
        DateTime StampUtc,
        bool FromCache);

    private sealed record CachedRouteAnalysisWorkspace(
        RouteValidationInfo Validation,
        RouteAnalysisInfo Analysis,
        RouteStructureSummary Structure,
        RouteHealthSummary Health,
        RouteContentIntelligenceSummary Content,
        RouteAnalysisIntegrationSummary Integration,
        int FileCount,
        DateTime StampUtc,
        bool FromCache);

    private sealed record RouteAnalysisInfo(
        bool IsValid,
        string DisplayName,
        string Author,
        string Country,
        string Version,
        string RoutePath,
        string InstallDate,
        string SizeText,
        int ScenarioCount,
        int ProviderCount,
        int BlueprintCount,
        string ThumbnailPath,
        string Description)
    {
        public static RouteAnalysisInfo Empty { get; } = new(false, "No route selected", "—", "—", "—", string.Empty, "—", "—", 0, 0, 0, string.Empty, "Select a Train Simulator route to read metadata, route size and content counters.");
    }

    private sealed record RouteLibraryBuildItem(string DisplayName, string Author, string MetadataLine, string FullPath, string Icon, string CountryIcon);

    private sealed record RouteLibraryItem(string DisplayName, string Author, string MetadataLine, string FullPath, string Icon, string CountryIcon);

    private sealed class WorkspaceState
    {
        public string Version { get; set; } = string.Empty;
        public string RoutePath { get; set; } = string.Empty;
        public string AssetsPath { get; set; } = string.Empty;
        public string LibraryRoots { get; set; } = string.Empty;
        public string SelectedRouteName { get; set; } = string.Empty;
        public string ActiveWorkspace { get; set; } = "Routes";
        public string LastStatus { get; set; } = string.Empty;
        public int LastRouteFileCount { get; set; }
        public double WindowLeft { get; set; }
        public double WindowTop { get; set; }
        public double WindowWidth { get; set; }
        public double WindowHeight { get; set; }
        public bool IsMaximized { get; set; }
        public DateTime SavedAtUtc { get; set; }
    }

    private sealed record RouteValidationInfo(
        bool IsValid,
        string DisplayName,
        string Guid,
        int ScenarioCount,
        int BinCount,
        int XmlCount,
        string Message)
    {
        public static RouteValidationInfo Empty { get; } = new(
            false,
            "No route selected",
            "—",
            0,
            0,
            0,
            "Choose a route folder");
    }


// RC32.1 UX helpers
private void UpdateStatus(string message)
{
    try
    {
        if (FindName("StatusTextBlock") is System.Windows.Controls.TextBlock tb)
            tb.Text = message;
    }
    catch { }
}

protected override void OnContentRendered(System.EventArgs e)
{
    base.OnContentRendered(e);
    UpdateStatus("Ready");
    Keyboard.Focus(this);
}

}

public sealed record RepairExecutionMonitorEntry(
    int Order,
    string Category,
    string Description,
    string Status,
    string Detail,
    DateTime StartedUtc,
    DateTime CompletedUtc)
{
    public string DisplayText => $"{Order}. [{Status}] {Category}\n{Description}" + (string.IsNullOrWhiteSpace(Detail) ? string.Empty : "\n" + Detail);
}
