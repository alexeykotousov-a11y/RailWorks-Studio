using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace RailWorksStudio.App;

/// <summary>
/// RC27.3 commercial UI command audit release guard.
/// Keeps a small runtime lock/manifest so the release candidate can detect version drift,
/// missing writable storage and stale cache/session state before the user starts long scans.
/// </summary>
public static class CommercialFinalFreezeService
{
    public const string ReleaseStage = "RC29.6.1";
    public const string ProductVersion = "29.0";
    public const string ReleaseName = "Workspace Functional Audit";

    private static readonly string FreezeDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RailWorksStudio",
        "Release");

    public static string FreezeLockPath => Path.Combine(FreezeDirectory, "rc29-workspace-functional-audit.lock.json");

    public static CommercialReleaseReadinessCheck ValidateFinalFreeze(string workspaceStatePath, string startupCachePath)
    {
        try
        {
            Directory.CreateDirectory(FreezeDirectory);

            var runtimeVersion = GetRuntimeVersion();
            var informationalVersion = GetInformationalVersion();

            if (!runtimeVersion.StartsWith(ProductVersion, StringComparison.OrdinalIgnoreCase))
            {
                return CommercialReleaseReadinessCheck.Blocking(
                    "Версия финальной фиксации",
                    $"Несовпадение runtime-версии. Ожидалось {ProductVersion}, фактически {runtimeVersion}.");
            }

            if (!informationalVersion.Contains(ReleaseStage, StringComparison.OrdinalIgnoreCase))
            {
                return CommercialReleaseReadinessCheck.Warning(
                    "Идентичность финальной фиксации",
                    $"Informational version не содержит {ReleaseStage}: {informationalVersion}");
            }

            var manifest = new CommercialFinalFreezeManifest(
                ReleaseStage,
                ProductVersion,
                ReleaseName,
                runtimeVersion,
                informationalVersion,
                DateTimeOffset.UtcNow,
                File.Exists(workspaceStatePath),
                File.Exists(startupCachePath),
                RuntimeDiagnosticsService.CurrentLogPath,
                Process.GetCurrentProcess().ProcessName);

            var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FreezeLockPath, json);

            return CommercialReleaseReadinessCheck.Pass(
                "Lock финальной фиксации",
                $"{ReleaseStage} — lock обновлён, версия согласована.");
        }
        catch (Exception ex)
        {
            return CommercialReleaseReadinessCheck.Blocking(
                "Lock финальной фиксации",
                "Не удалось создать или проверить lock коммерческой фиксации: " + ex.Message);
        }
    }

    public static string BuildFooterStatus(CommercialReleaseReadinessSnapshot readiness)
    {
        var readinessText = readiness.BlockingChecks > 0
            ? $"блокировано: {readiness.BlockingChecks:N0}"
            : readiness.WarningChecks > 0
                ? $"предупреждения: {readiness.WarningChecks:N0}"
                : "готово";

        return $"{ReleaseStage} • Финальная фиксация • {readinessText}";
    }

    private static string GetRuntimeVersion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "unknown" : version.ToString();
    }

    private static string GetInformationalVersion()
    {
        var attribute = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>();

        return string.IsNullOrWhiteSpace(attribute?.InformationalVersion)
            ? "unknown"
            : attribute.InformationalVersion;
    }
}

public sealed record CommercialFinalFreezeManifest(
    string ReleaseStage,
    string ProductVersion,
    string ReleaseName,
    string RuntimeVersion,
    string InformationalVersion,
    DateTimeOffset RefreshedAtUtc,
    bool WorkspaceStateExists,
    bool StartupCacheExists,
    string DiagnosticsLogPath,
    string ProcessName);
