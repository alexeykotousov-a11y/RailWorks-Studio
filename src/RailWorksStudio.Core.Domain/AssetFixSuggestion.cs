namespace RailWorksStudio.Core.Domain;

public class AssetFixSuggestion
{
    public string MissingAsset { get; set; } = "";
    public string SuggestedAsset { get; set; } = "";
    public double Confidence { get; set; }
    public string Provider { get; set; } = "";
    public string Product { get; set; } = "";
    public string Blueprint { get; set; } = "";
    public string Type { get; set; } = "";
    public string Path { get; set; } = "";
    public string Reason { get; set; } = "";
}
