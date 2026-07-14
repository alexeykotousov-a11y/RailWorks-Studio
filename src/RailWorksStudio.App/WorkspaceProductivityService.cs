using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RailWorksStudio.App;

internal sealed record RecentRouteEntry(string DisplayName, string FullPath, DateTime LastOpenedUtc);

internal sealed class WorkspaceProductivityService
{
    private const int MaximumRecentRoutes = 6;
    private readonly string _statePath;
    private readonly List<RecentRouteEntry> _recentRoutes = new();

    public WorkspaceProductivityService()
    {
        var stateRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RailWorksStudio");
        _statePath = Path.Combine(stateRoot, "recent-routes.json");
    }

    public IReadOnlyList<RecentRouteEntry> RecentRoutes => _recentRoutes;

    public void Load()
    {
        _recentRoutes.Clear();
        try
        {
            if (!File.Exists(_statePath))
            {
                return;
            }

            var json = File.ReadAllText(_statePath);
            var entries = JsonSerializer.Deserialize<List<RecentRouteEntry>>(json) ?? new List<RecentRouteEntry>();
            _recentRoutes.AddRange(entries
                .Where(entry => !string.IsNullOrWhiteSpace(entry.FullPath) && Directory.Exists(entry.FullPath))
                .OrderByDescending(entry => entry.LastOpenedUtc)
                .Take(MaximumRecentRoutes));
        }
        catch
        {
            _recentRoutes.Clear();
        }
    }

    public void RegisterRoute(string displayName, string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || !Directory.Exists(fullPath))
        {
            return;
        }

        var normalizedPath = Path.GetFullPath(fullPath);
        _recentRoutes.RemoveAll(entry => string.Equals(entry.FullPath, normalizedPath, StringComparison.OrdinalIgnoreCase));
        _recentRoutes.Insert(0, new RecentRouteEntry(
            string.IsNullOrWhiteSpace(displayName) ? Path.GetFileName(normalizedPath) : displayName,
            normalizedPath,
            DateTime.UtcNow));

        if (_recentRoutes.Count > MaximumRecentRoutes)
        {
            _recentRoutes.RemoveRange(MaximumRecentRoutes, _recentRoutes.Count - MaximumRecentRoutes);
        }

        Save();
    }

    private void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(_statePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_statePath, JsonSerializer.Serialize(_recentRoutes, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
        }
        catch
        {
            // Productivity state must never block the main workflow.
        }
    }
}
