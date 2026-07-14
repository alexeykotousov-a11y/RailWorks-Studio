using System.Threading;
using RailWorksStudio.Core.Domain;

namespace RailWorksStudio.Core.Application;

public class RouteAssetScannerReal
{
    private readonly BlueprintDependencyEngine _dependencyEngine = new();

    public List<AssetItem> Scan(string routePath)
    {
        return Scan(routePath, string.Empty);
    }

    public List<AssetItem> Scan(string routePath, string assetsPath)
    {
        return _dependencyEngine.FindMissing(routePath, assetsPath);
    }

    public List<AssetItem> Scan(string routePath, AssetDatabaseIndex index)
    {
        return Scan(routePath, index, CancellationToken.None);
    }

    public List<AssetItem> Scan(string routePath, AssetDatabaseIndex index, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _dependencyEngine.FindMissing(routePath, index, cancellationToken);
    }
}
