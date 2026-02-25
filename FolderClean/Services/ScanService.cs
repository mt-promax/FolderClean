using System.IO;
using FolderClean.Models;

namespace FolderClean.Services;

/// <summary>
/// Scans a directory tree on a background thread and reports progress via IProgress&lt;T&gt;.
/// All public methods are designed to be called from Task.Run — they are synchronous internally.
/// </summary>
public static class ScanService
{
    /// <summary>
    /// Entry point called from MainViewModel via Task.Run.
    /// Enumerates rootPath recursively, reporting progress every 50 folders.
    /// Access-denied directories are collected and included in the final report.
    /// Throws OperationCanceledException if token is cancelled.
    /// </summary>
    public static ScanResult Scan(
        string rootPath,
        IProgress<ScanProgressReport>? progress,
        CancellationToken token)
    {
        int folderCount = 0;
        long totalBytes = 0L;
        var deniedPaths = new List<string>();

        EnumerateRecursive(rootPath, progress, token, ref folderCount, ref totalBytes, deniedPaths);

        // Final report: IsComplete = true — fires unconditionally even if folderCount == 0
        progress?.Report(new ScanProgressReport(folderCount, totalBytes, rootPath, IsComplete: true));

        return new ScanResult(folderCount, totalBytes, deniedPaths);
    }

    private static void EnumerateRecursive(
        string path,
        IProgress<ScanProgressReport>? progress,
        CancellationToken token,
        ref int folderCount,
        ref long totalBytes,
        List<string> deniedPaths)
    {
        token.ThrowIfCancellationRequested();

        // Enumerate immediate subdirectories only — RecurseSubdirectories is NOT used
        // because it prevents per-directory error handling and denied-path collection.
        IEnumerable<string> subdirs;
        try
        {
            subdirs = Directory.EnumerateDirectories(path);
        }
        catch (UnauthorizedAccessException)
        {
            deniedPaths.Add(path);
            return;
        }
        catch (IOException)
        {
            // Covers: device not ready, path too long on non-manifest builds, junction loops
            deniedPaths.Add(path);
            return;
        }

        foreach (string subdir in subdirs)
        {
            token.ThrowIfCancellationRequested();

            long dirSize = 0L;
            try
            {
                // Sum file sizes for this single directory level (not recursive).
                // IgnoreInaccessible = true is safe here because we enumerate files
                // in one directory (not subdirectories) — the root-level bug in
                // EnumerationOptions.IgnoreInaccessible does not apply at file level.
                dirSize = Directory
                    .EnumerateFiles(subdir, "*", new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = false
                    })
                    .Sum(f =>
                    {
                        try { return new FileInfo(f).Length; }
                        catch { return 0L; }
                    });
            }
            catch (UnauthorizedAccessException)
            {
                deniedPaths.Add(subdir);
                continue;
            }
            catch (IOException)
            {
                deniedPaths.Add(subdir);
                continue;
            }

            folderCount++;
            totalBytes += dirSize;

            // Throttle: report every 50 folders to prevent UI message pump flooding.
            // At 100,000 folders this means ~2,000 cross-thread marshal operations
            // instead of 100,000.
            if (folderCount % 50 == 0)
            {
                progress?.Report(new ScanProgressReport(folderCount, totalBytes, subdir));
            }

            // Recurse depth-first
            EnumerateRecursive(subdir, progress, token, ref folderCount, ref totalBytes, deniedPaths);
        }
    }
}

/// <summary>
/// Final result returned from ScanService.Scan after enumeration completes.
/// </summary>
public sealed record ScanResult(
    int FolderCount,
    long TotalBytes,
    IReadOnlyList<string> DeniedPaths
);
