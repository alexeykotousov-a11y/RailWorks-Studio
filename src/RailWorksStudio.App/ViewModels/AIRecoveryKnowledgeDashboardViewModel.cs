using System.Collections.ObjectModel;
using RailWorksStudio.Core.Application;

namespace RailWorksStudio.App.ViewModels;

public sealed class AIRecoveryKnowledgeDashboardViewModel : ViewModelBase
{
    private readonly AIRecoveryKnowledgeDatabaseService _databaseService = new();
    private readonly AIRecoveryKnowledgeDashboardService _dashboardService;

    public AIRecoveryKnowledgeDashboardViewModel()
    {
        _dashboardService = new AIRecoveryKnowledgeDashboardService(_databaseService);
    }

    public ObservableCollection<AIRecoveryKnowledgeDashboardItem> TopKnownFixes { get; } = new();
    public ObservableCollection<string> FrequentMissingAssets { get; } = new();
    public ObservableCollection<string> BestProviders { get; } = new();

    public string Title => "AI Recovery Knowledge Database";
    public string Summary { get; private set; } = "Knowledge database is ready.";
    public int TotalRecords { get; private set; }
    public int SuccessfulRecords { get; private set; }
    public int FailedRecords { get; private set; }
    public double AverageConfidence { get; private set; }
    public double SuccessRatePercent { get; private set; }

    public void Refresh()
    {
        var dashboard = _dashboardService.BuildDashboard();

        TotalRecords = dashboard.TotalRecords;
        SuccessfulRecords = dashboard.SuccessfulRecords;
        FailedRecords = dashboard.FailedRecords;
        AverageConfidence = dashboard.AverageConfidence;
        SuccessRatePercent = dashboard.SuccessRatePercent;
        Summary = dashboard.SummaryText;
        OnAllPropertiesChanged();

        Replace(TopKnownFixes, dashboard.TopKnownFixes);
        Replace(FrequentMissingAssets, dashboard.FrequentMissingAssets);
        Replace(BestProviders, dashboard.BestProviders);
    }

    public void AddLearningSample(RestoreVerificationResult result, string resolvedAssetPath, string sourceProvider, string routeName)
    {
        _databaseService.LearnFromVerification(result, resolvedAssetPath, sourceProvider, routeName);
        Refresh();
    }

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> values)
    {
        collection.Clear();
        foreach (var value in values)
            collection.Add(value);
    }
}
