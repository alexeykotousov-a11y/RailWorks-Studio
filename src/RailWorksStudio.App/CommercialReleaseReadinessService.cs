using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RailWorksStudio.App;

public sealed class CommercialReleaseReadinessService
{
    public CommercialReleaseReadinessSnapshot Validate(
        string? routePath,
        string? assetsPath,
        string workspaceStatePath,
        string startupCachePath)
    {
        var checks = new List<CommercialReleaseReadinessCheck>();

        checks.Add(ValidateWritableAppDataFolder());
        checks.Add(ValidateFileHealth("Состояние рабочей области", workspaceStatePath, required: false));
        checks.Add(ValidateFileHealth("Кэш запуска", startupCachePath, required: false));
        checks.Add(ValidateSelectedRoute(routePath));
        checks.Add(ValidateAssetsFolder(assetsPath));
        checks.Add(ValidateRuntimeDiagnostics());
        checks.Add(ValidateProcessMemoryHeadroom());
        checks.Add(CommercialFinalFreezeService.ValidateFinalFreeze(workspaceStatePath, startupCachePath));

        var warnings = checks.Count(check => check.Severity == CommercialReleaseReadinessSeverity.Warning);
        var failures = checks.Count(check => check.Severity == CommercialReleaseReadinessSeverity.Blocking);
        var passed = checks.Count(check => check.Severity == CommercialReleaseReadinessSeverity.Pass);

        var shortStatus = failures > 0
            ? $"{failures} блокирующих проблем"
            : warnings > 0
                ? $"{warnings} предупреждений"
                : "готово";

        return new CommercialReleaseReadinessSnapshot(
            DateTime.UtcNow,
            passed,
            warnings,
            failures,
            shortStatus,
            checks.ToArray());
    }

    private static CommercialReleaseReadinessCheck ValidateWritableAppDataFolder()
    {
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var folder = Path.Combine(appData, "RailWorksStudio");
            Directory.CreateDirectory(folder);

            var testFile = Path.Combine(folder, ".release-readiness-write-test");
            File.WriteAllText(testFile, DateTime.UtcNow.ToString("O"));
            File.Delete(testFile);

            return CommercialReleaseReadinessCheck.Pass("Данные приложения", "Папка настроек/кэша доступна для записи.");
        }
        catch (Exception ex)
        {
            return CommercialReleaseReadinessCheck.Blocking("Данные приложения", "Папка настроек/кэша недоступна для записи: " + ex.Message);
        }
    }

    private static CommercialReleaseReadinessCheck ValidateFileHealth(string name, string filePath, bool required)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return required
                    ? CommercialReleaseReadinessCheck.Blocking(name, "Путь к файлу пустой.")
                    : CommercialReleaseReadinessCheck.Warning(name, "Путь к файлу пустой; файл будет создан при необходимости.");
            }

            if (!File.Exists(filePath))
            {
                return required
                    ? CommercialReleaseReadinessCheck.Blocking(name, "Обязательный файл отсутствует: " + filePath)
                    : CommercialReleaseReadinessCheck.Warning(name, "Файл ещё не существует; он будет создан после первого использования.");
            }

            using var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return stream.Length > 0
                ? CommercialReleaseReadinessCheck.Pass(name, $"Читается ({stream.Length:N0} байт).")
                : CommercialReleaseReadinessCheck.Warning(name, "Файл существует, но пустой; он будет заменён при следующем сохранении.");
        }
        catch (Exception ex)
        {
            return CommercialReleaseReadinessCheck.Warning(name, "Файл существует, но его не удалось безопасно прочитать: " + ex.Message);
        }
    }

    private static CommercialReleaseReadinessCheck ValidateRuntimeDiagnostics()
    {
        try
        {
            var logPath = RuntimeDiagnosticsService.CurrentLogPath;
            var logFolder = Path.GetDirectoryName(logPath);

            if (string.IsNullOrWhiteSpace(logFolder))
            {
                return CommercialReleaseReadinessCheck.Warning("Диагностика выполнения", "Путь к папке диагностики пустой.");
            }

            Directory.CreateDirectory(logFolder);

            var probePath = Path.Combine(logFolder, ".diagnostics-write-test");
            File.WriteAllText(probePath, DateTime.UtcNow.ToString("O"));
            File.Delete(probePath);

            return CommercialReleaseReadinessCheck.Pass("Диагностика выполнения", "Папка журнала диагностики доступна для записи.");
        }
        catch (Exception ex)
        {
            return CommercialReleaseReadinessCheck.Warning("Диагностика выполнения", "Папка журнала диагностики не полностью доступна для записи: " + ex.Message);
        }
    }

    private static CommercialReleaseReadinessCheck ValidateProcessMemoryHeadroom()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            var privateMemoryMb = process.PrivateMemorySize64 / 1024d / 1024d;

            if (privateMemoryMb >= 1536)
            {
                return CommercialReleaseReadinessCheck.Warning("Запас памяти", $"Память процесса высокая ({privateMemoryMb:N0} МБ). Перед очень большим сканированием лучше перезапустить приложение, если отзывчивость снизилась.");
            }

            return CommercialReleaseReadinessCheck.Pass("Запас памяти", $"Память процесса в норме ({privateMemoryMb:N0} МБ).");
        }
        catch (Exception ex)
        {
            return CommercialReleaseReadinessCheck.Warning("Запас памяти", "Не удалось безопасно прочитать память процесса: " + ex.Message);
        }
    }

    private static CommercialReleaseReadinessCheck ValidateSelectedRoute(string? routePath)
    {
        if (string.IsNullOrWhiteSpace(routePath))
        {
            return CommercialReleaseReadinessCheck.Warning("Выбранный маршрут", "Маршрут не выбран. Сканирование отключено до выбора маршрута.");
        }

        if (!Directory.Exists(routePath))
        {
            return CommercialReleaseReadinessCheck.Blocking("Выбранный маршрут", "Путь выбранного маршрута не существует: " + routePath);
        }

        var hasRouteProperties = File.Exists(Path.Combine(routePath, "RouteProperties.xml"));
        var hasScenarios = Directory.Exists(Path.Combine(routePath, "Scenarios"));

        if (hasRouteProperties || hasScenarios)
        {
            return CommercialReleaseReadinessCheck.Pass("Выбранный маршрут", "Папка маршрута доступна.");
        }

        return CommercialReleaseReadinessCheck.Warning("Выбранный маршрут", "Папка существует, но не похожа на конкретную папку маршрута Train Simulator.");
    }

    private static CommercialReleaseReadinessCheck ValidateAssetsFolder(string? assetsPath)
    {
        if (string.IsNullOrWhiteSpace(assetsPath))
        {
            return CommercialReleaseReadinessCheck.Warning("Папка Assets", "Папка Assets ещё не выбрана; поиск package/provider будет ограничен.");
        }

        if (!Directory.Exists(assetsPath))
        {
            return CommercialReleaseReadinessCheck.Warning("Папка Assets", "Путь папки Assets не существует: " + assetsPath);
        }

        return CommercialReleaseReadinessCheck.Pass("Папка Assets", "Папка Assets доступна.");
    }
}

public sealed record CommercialReleaseReadinessSnapshot(
    DateTime CheckedAtUtc,
    int PassedChecks,
    int WarningChecks,
    int BlockingChecks,
    string ShortStatus,
    CommercialReleaseReadinessCheck[] Checks)
{
    public bool IsReady => BlockingChecks == 0;

    public string Summary => BlockingChecks > 0
        ? $"Готовность к релизу требует внимания • {BlockingChecks:N0} блокирующих проблем, {WarningChecks:N0} предупреждений."
        : WarningChecks > 0
            ? $"Готовность к релизу допустима • {WarningChecks:N0} предупреждений."
            : "Готовность к релизу подтверждена.";

    public string UserAction => BlockingChecks > 0
        ? "Откройте диагностику, исправьте блокирующие проблемы путей/доступа и повторите операцию."
        : WarningChecks > 0
            ? "Приложение можно использовать; проверьте предупреждения перед долгими сканами или упаковкой релиза."
            : "Приложение готово к обычному сканированию и восстановлению.";

    public static CommercialReleaseReadinessSnapshot Empty { get; } = new(
        DateTime.MinValue,
        0,
        0,
        0,
        "не проверено",
        Array.Empty<CommercialReleaseReadinessCheck>());
}

public sealed record CommercialReleaseReadinessCheck(
    string Name,
    CommercialReleaseReadinessSeverity Severity,
    string Message)
{
    public static CommercialReleaseReadinessCheck Pass(string name, string message) => new(name, CommercialReleaseReadinessSeverity.Pass, message);
    public static CommercialReleaseReadinessCheck Warning(string name, string message) => new(name, CommercialReleaseReadinessSeverity.Warning, message);
    public static CommercialReleaseReadinessCheck Blocking(string name, string message) => new(name, CommercialReleaseReadinessSeverity.Blocking, message);
}

public enum CommercialReleaseReadinessSeverity
{
    Pass,
    Warning,
    Blocking
}
