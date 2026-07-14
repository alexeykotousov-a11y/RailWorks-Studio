using System;
using System.IO;
using System.Text;
using System.Threading;

namespace RailWorksStudio.App;

/// <summary>
/// RC27.3 commercial diagnostics layer with Russian user-facing messages.
/// Writes compact, append-only runtime diagnostics without blocking the UI thread for long scans.
/// </summary>
public static class RuntimeDiagnosticsService
{
    private static readonly object SyncRoot = new();
    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RailWorksStudio",
        "Logs");

    public static string CurrentLogPath => Path.Combine(LogDirectory, "runtime.log");

    public static void RecordInfo(string area, string message)
    {
        Write("INFO", area, message, null);
    }

    public static void RecordWarning(string area, string message)
    {
        Write("WARN", area, message, null);
    }

    public static void RecordException(string area, Exception exception)
    {
        Write("ERROR", area, exception.Message, exception);
    }


    public static string BuildUserFacingDiagnosticsSummary()
    {
        try
        {
            var logPath = CurrentLogPath;
            var logFolder = Path.GetDirectoryName(logPath) ?? string.Empty;
            var logExists = File.Exists(logPath);
            var logSize = logExists ? new FileInfo(logPath).Length : 0L;

            return $"Диагностика: {(logExists ? "активна" : "готова")} • Журнал: {logPath} • Размер: {logSize:N0} байт";
        }
        catch (Exception ex)
        {
            return "Не удалось безопасно прочитать состояние диагностики: " + ex.Message;
        }
    }

    public static string ToUserMessage(string operationName, Exception exception)
    {
        var safeMessage = exception switch
        {
            UnauthorizedAccessException => "нет доступа к одной из выбранных папок",
            DirectoryNotFoundException => "одна из выбранных папок больше не существует",
            FileNotFoundException => "один из ожидаемых файлов больше не существует",
            IOException => "ошибка операции файловой системы",
            _ => exception.Message
        };

        return $"Операция {operationName} завершилась с ошибкой: {safeMessage}. Диагностика сохранена: {CurrentLogPath}";
    }

    private static void Write(string level, string area, string message, Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var builder = new StringBuilder(512);
            builder.Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz"));
            builder.Append(" [").Append(level).Append("] ");
            builder.Append(area).Append(" | Thread ").Append(Environment.CurrentManagedThreadId).Append(" | ");
            builder.AppendLine(message);

            if (exception != null)
            {
                builder.AppendLine(exception.GetType().FullName);
                builder.AppendLine(exception.ToString());
            }

            lock (SyncRoot)
            {
                File.AppendAllText(CurrentLogPath, builder.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // Diagnostics must never crash or block the commercial UI.
        }
    }
}
