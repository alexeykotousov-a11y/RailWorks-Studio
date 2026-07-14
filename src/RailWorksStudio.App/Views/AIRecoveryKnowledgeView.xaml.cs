using RailWorksStudio.App.ViewModels;

namespace RailWorksStudio.App.Views;

public partial class AIRecoveryKnowledgeView : System.Windows.Controls.UserControl
{
    public AIRecoveryKnowledgeView()
    {
        InitializeComponent();
        var viewModel = new AIRecoveryKnowledgeDashboardViewModel();
        viewModel.Refresh();
        DataContext = viewModel;
    }
}
