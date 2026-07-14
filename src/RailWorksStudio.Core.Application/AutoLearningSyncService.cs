namespace RailWorksStudio.Core.Application;

public class AutoLearningSyncService
{
    private readonly List<string> _successfulRestores = new();

    public void Learn(string assetPath)
    {
        if (!_successfulRestores.Contains(assetPath))
            _successfulRestores.Add(assetPath);
    }

    public IReadOnlyList<string> GetLearnedAssets() => _successfulRestores;
}
