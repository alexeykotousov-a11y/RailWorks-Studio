using System.Collections.ObjectModel;
using RailWorksStudio.Core.Application.AI.Knowledge;

namespace RailWorksStudio.App.ViewModels;

public class AIRecoveryViewModel : ViewModelBase
{
    private readonly RecoveryKnowledgeBase _knowledgeBase = new();

    public ObservableCollection<string> Recommendations { get; } = new();

    public string Status => "AI Recovery Connected";

    public int KnowledgeEntries => _knowledgeBase.Entries.Count;

    public double KnowledgeConfidence =>
        _knowledgeBase.Entries.Count == 0
            ? 0
            : _knowledgeBase.Entries.Average(x => x.Confidence);
}
