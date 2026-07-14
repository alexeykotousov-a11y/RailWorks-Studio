namespace RailWorksStudio.Core.Application;

public class AIRestoreVerificationService
{
    public RestoreVerificationResult Verify(string assetPath, double confidence)
    {
        return new RestoreVerificationResult
        {
            AssetPath = assetPath,
            Confidence = confidence,
            IsValid = confidence >= 80,
            Message = confidence >= 80 ? "Restore verified" : "Manual review required"
        };
    }
}
