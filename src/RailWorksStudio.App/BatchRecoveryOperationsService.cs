using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RailWorksStudio.App;

public sealed class BatchRouteOperationItem
{
    public BatchRouteOperationItem(string displayName, string fullPath)
    {
        DisplayName = displayName;
        FullPath = fullPath;
    }

    public bool IsSelected { get; set; }
    public string DisplayName { get; }
    public string FullPath { get; }
    public int HealthScore { get; set; }
    public string Strategy { get; set; } = "Не оценено";
    public string Status { get; set; } = "Ожидает";
    public string Detail { get; set; } = "Маршрут ещё не включён в пакетный анализ.";
    public string DisplayText => $"{DisplayName} • Health {HealthScore}% • {Strategy} • {Status}";
}

public sealed class BatchRecoveryOperationsService
{
    public IReadOnlyList<BatchRouteOperationItem> Build(IEnumerable<(string Name, string Path)> routes)
        => routes
            .Where(item => !string.IsNullOrWhiteSpace(item.Path))
            .GroupBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(item => new BatchRouteOperationItem(item.Name, item.Path))
            .ToArray();

    public string Export(string filePath, IEnumerable<BatchRouteOperationItem> jobs)
    {
        var rows = jobs.ToArray();
        var builder = new StringBuilder();
        builder.AppendLine("RailWorks Studio RC39.1 — Enterprise Reporting & Recovery Analytics");
        builder.AppendLine("Created: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        builder.AppendLine();
        foreach (var job in rows)
        {
            builder.AppendLine($"[{job.Status}] {job.DisplayName}");
            builder.AppendLine($"Path: {job.FullPath}");
            builder.AppendLine($"Health: {job.HealthScore}%");
            builder.AppendLine($"Strategy: {job.Strategy}");
            builder.AppendLine($"Detail: {job.Detail}");
            builder.AppendLine();
        }
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllText(filePath, builder.ToString(), new UTF8Encoding(true));
        return filePath;
    }
}
