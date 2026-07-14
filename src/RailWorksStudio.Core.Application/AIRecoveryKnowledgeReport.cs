namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeReport
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Title { get; set; } = "AI Recovery Knowledge Database Report";
    public AIRecoveryKnowledgeDashboard Dashboard { get; set; } = new();
    public string PlainText { get; set; } = string.Empty;
    public string JsonText { get; set; } = string.Empty;
}
