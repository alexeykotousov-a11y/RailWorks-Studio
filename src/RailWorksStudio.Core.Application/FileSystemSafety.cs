using System.Threading;

namespace RailWorksStudio.Core.Application;

/// <summary>
/// Centralized safe file-system enumeration for large Train Simulator folders.
/// It avoids failing the whole scan when one subfolder is locked, inaccessible or contains invalid metadata.
/// RC26.1: uses streaming Directory.Enumerate* APIs and small reusable counters so large route folders
/// are not materialized into temporary arrays during commercial scans.
/// </summary>
public static class FileSystemSafety
{
    private static int _skippedEntries;

    public static int SkippedEntries => Volatile.Read(ref _skippedEntries);

    public static void ResetDiagnostics()
    {
        Volatile.Write(ref _skippedEntries, 0);
    }

    private static void MarkSkippedEntry()
    {
        Interlocked.Increment(ref _skippedEntries);
    }

    public static IEnumerable<string> EnumerateFiles(string root, string pattern = "*.*", int? limit = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            yield break;
        }

        var remaining = limit ?? int.MaxValue;
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0 && remaining > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = pending.Pop();

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(current, pattern);
            }
            catch
            {
                MarkSkippedEntry();
                files = Array.Empty<string>();
            }

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return file;
                remaining--;
                if (remaining <= 0)
                {
                    yield break;
                }
            }

            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(current);
            }
            catch
            {
                MarkSkippedEntry();
                directories = Array.Empty<string>();
            }

            foreach (var directory in directories)
            {
                cancellationToken.ThrowIfCancellationRequested();
                pending.Push(directory);
            }
        }
    }

    public static IEnumerable<string> EnumerateDirectories(string root, int? limit = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
        {
            yield break;
        }

        var remaining = limit ?? int.MaxValue;
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0 && remaining > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = pending.Pop();
            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(current);
            }
            catch
            {
                MarkSkippedEntry();
                directories = Array.Empty<string>();
            }

            foreach (var directory in directories)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return directory;
                pending.Push(directory);
                remaining--;
                if (remaining <= 0)
                {
                    yield break;
                }
            }
        }
    }

    public static int CountFiles(string root, string pattern = "*.*", int? limit = null, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var _ in EnumerateFiles(root, pattern, limit, cancellationToken))
        {
            count++;
        }

        return count;
    }

    public static int CountDirectories(string root, int? limit = null, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var _ in EnumerateDirectories(root, limit, cancellationToken))
        {
            count++;
        }

        return count;
    }
}
