using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RailWorksStudio.App;

public sealed class CommercialStartupCacheService
{
    private const int MaxSnapshots = 256;
    private readonly object _gate = new();
    private readonly Dictionary<string, RouteStartupSnapshot> _snapshots = new(StringComparer.OrdinalIgnoreCase);
    private bool _loaded;

    public void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        lock (_gate)
        {
            if (_loaded)
            {
                return;
            }

            try
            {
                if (File.Exists(CacheFilePath))
                {
                    var json = File.ReadAllText(CacheFilePath);
                    var cache = JsonSerializer.Deserialize<RouteStartupCacheFile>(json);
                    foreach (var snapshot in cache?.Routes ?? Enumerable.Empty<RouteStartupSnapshot>())
                    {
                        if (!string.IsNullOrWhiteSpace(snapshot.RoutePath))
                        {
                            _snapshots[snapshot.RoutePath] = snapshot;
                        }
                    }
                }
            }
            catch
            {
                _snapshots.Clear();
            }
            finally
            {
                _loaded = true;
            }
        }
    }

    public bool TryGetFreshSnapshot(string routePath, DateTime stampUtc, out RouteStartupSnapshot snapshot)
    {
        EnsureLoaded();
        lock (_gate)
        {
            if (_snapshots.TryGetValue(routePath, out snapshot!) && snapshot.StampUtc == stampUtc)
            {
                return true;
            }
        }

        snapshot = RouteStartupSnapshot.Empty;
        return false;
    }

    public void UpdateSnapshot(RouteStartupSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot.RoutePath))
        {
            return;
        }

        EnsureLoaded();
        lock (_gate)
        {
            _snapshots[snapshot.RoutePath] = snapshot with { CachedAtUtc = DateTime.UtcNow };
            TrimNoLock();
        }
    }

    public async Task WarmupAsync(
        IEnumerable<string> routePaths,
        Func<string, CancellationToken, RouteStartupSnapshot?> snapshotFactory,
        CancellationToken cancellationToken)
    {
        EnsureLoaded();

        foreach (var routePath in routePaths.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).Take(32))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var snapshot = snapshotFactory(routePath, cancellationToken);
                if (snapshot is not null)
                {
                    UpdateSnapshot(snapshot);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Warmup is an optional startup accelerator and must never block the UI.
            }

            await Task.Yield();
        }

        Save();
    }

    public void Save()
    {
        EnsureLoaded();
        try
        {
            RouteStartupSnapshot[] routes;
            lock (_gate)
            {
                routes = _snapshots.Values
                    .OrderByDescending(snapshot => snapshot.CachedAtUtc)
                    .Take(MaxSnapshots)
                    .ToArray();
            }

            var folder = Path.GetDirectoryName(CacheFilePath);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var payload = new RouteStartupCacheFile
            {
                Version = "RC27.3",
                SavedAtUtc = DateTime.UtcNow,
                Routes = routes
            };

            var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = false });
            File.WriteAllText(CacheFilePath, json);
        }
        catch
        {
            // Cache writes are best-effort only.
        }
    }

    private void TrimNoLock()
    {
        if (_snapshots.Count <= MaxSnapshots)
        {
            return;
        }

        foreach (var key in _snapshots.Values
                     .OrderBy(snapshot => snapshot.CachedAtUtc)
                     .Take(_snapshots.Count - MaxSnapshots)
                     .Select(snapshot => snapshot.RoutePath)
                     .ToArray())
        {
            _snapshots.Remove(key);
        }
    }

    public static string CacheFilePath
    {
        get
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "RailWorksStudio", "startup-route-cache-rc26.json");
        }
    }

    private sealed class RouteStartupCacheFile
    {
        public string Version { get; set; } = string.Empty;
        public DateTime SavedAtUtc { get; set; }
        public RouteStartupSnapshot[] Routes { get; set; } = Array.Empty<RouteStartupSnapshot>();
    }
}

public sealed record RouteStartupSnapshot(
    string RoutePath,
    string DisplayName,
    string Author,
    string Country,
    string Guid,
    int ScenarioCount,
    int FileCount,
    DateTime StampUtc,
    DateTime CachedAtUtc)
{
    public static RouteStartupSnapshot Empty { get; } = new(
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        string.Empty,
        0,
        0,
        DateTime.MinValue,
        DateTime.MinValue);
}
