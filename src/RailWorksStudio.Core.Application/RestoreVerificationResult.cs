namespace RailWorksStudio.Core.Application;

public class RestoreVerificationResult
{
    public string AssetPath { get; set; } = string.Empty;
    public bool IsValid { get; set; }
    public string Message { get; set; } = string.Empty;
    public double Confidence { get; set; }
}
