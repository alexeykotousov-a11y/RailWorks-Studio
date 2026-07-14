namespace RailWorksStudio.Core.Application;

public sealed class AIRecoveryKnowledgeDatabaseService
{
    private readonly AIRecoveryKnowledgeDatabase _database = new();

    public AIRecoveryKnowledgeDatabase Database => _database;

    public void LearnFromVerification(RestoreVerificationResult verificationResult, string resolvedAssetPath = "", string sourceProvider = "", string routeName = "")
    {
        if (verificationResult == null)
            throw new ArgumentNullException(nameof(verificationResult));

        _database.AddOrUpdate(new AIRecoveryKnowledgeRecord
        {
            MissingAssetPath = verificationResult.AssetPath,
            ResolvedAssetPath = resolvedAssetPath,
            SourceProvider = sourceProvider,
            RouteName = routeName,
            ConfidenceScore = verificationResult.Confidence,
            WasSuccessful = verificationResult.IsValid,
            Notes = verificationResult.Message
        });
    }

    public IReadOnlyList<AIRecoveryKnowledgeRecord> GetBestKnownFixes(string missingAssetPath, double minimumConfidence = 85)
    {
        return _database.FindCandidates(missingAssetPath, minimumConfidence).ToList();
    }

    public AIRecoveryKnowledgeSummary GetSummary() => _database.BuildSummary();
}
