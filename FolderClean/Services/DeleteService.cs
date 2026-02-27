using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using FolderClean.Models;
using Microsoft.VisualBasic.FileIO;

namespace FolderClean.Services;

/// <summary>
/// Synchronous batch deletion engine. Called via Task.Run from MainViewModel.
/// Follows the same pattern as ScanService: synchronous, stateless, testable.
///
/// CRITICAL: Do NOT call FileSystem.DeleteDirectory with UIOption.AllDialogs
/// — that shows Windows' own progress dialog. Use UIOption.OnlyErrorDialogs always.
///
/// CRITICAL: Progress&lt;T&gt; must be constructed on the UI thread (before Task.Run)
/// by the caller — same rule as ScanProgressReport in Phase 1.
/// </summary>
public static class DeleteService
{
    /// <summary>
    /// Deletes a batch of folder paths, reporting progress and collecting results.
    /// Deduplicates paths first (removes descendants of other paths in the list).
    /// Cancellation is checked between folders. Never throws for individual folder failures.
    /// Throws OperationCanceledException if token is cancelled between folders.
    /// </summary>
    public static List<DeleteResult> DeleteBatch(
        IReadOnlyList<string> paths,
        bool sendToRecycleBin,
        IProgress<DeleteProgressReport> progress,
        CancellationToken token)
    {
        var deduped = DeduplicatePaths(paths);
        var results = new List<DeleteResult>(deduped.Count);
        int completed = 0;

        foreach (var path in deduped)
        {
            token.ThrowIfCancellationRequested();

            var result = TryDeleteWithRetry(path, sendToRecycleBin);
            results.Add(result);
            completed++;

            progress.Report(new DeleteProgressReport(completed, deduped.Count, path));
        }

        return results;
    }

    /// <summary>
    /// Attempts to delete a single folder. Retries once on failure.
    /// For permanent mode: PathTooLongException falls back to Directory.Delete (respects longPathAware manifest).
    /// For recycle mode: PathTooLongException reported as error (no silent permanent-delete fallback).
    /// Returns a DeleteResult indicating success or failure with error message.
    /// </summary>
    private static DeleteResult TryDeleteWithRetry(string path, bool sendToRecycleBin)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                if (sendToRecycleBin)
                {
                    FileSystem.DeleteDirectory(
                        path,
                        UIOption.OnlyErrorDialogs,
                        RecycleOption.SendToRecycleBin);
                }
                else
                {
                    try
                    {
                        FileSystem.DeleteDirectory(
                            path,
                            UIOption.OnlyErrorDialogs,
                            RecycleOption.DeletePermanently);
                    }
                    catch (PathTooLongException)
                    {
                        // FileSystem.DeleteDirectory uses SHFileOperation which has 260-char limit.
                        // Directory.Delete respects the longPathAware app manifest — use as fallback.
                        Directory.Delete(path, recursive: true);
                    }
                }

                return new DeleteResult(path, true, null);
            }
            catch (Exception ex) when (attempt == 0)
            {
                // Swallow first attempt; brief pause before retry.
                _ = ex; // suppress unused variable warning
                Thread.Sleep(100);
            }
            catch (Exception ex)
            {
                return new DeleteResult(path, false, ex.Message);
            }
        }

        // Should not reach here, but satisfy compiler.
        return new DeleteResult(path, false, "Unknown error after retry.");
    }

    /// <summary>
    /// Removes paths that are descendants of other paths in the list.
    /// Prevents "directory not found" errors when a parent is deleted first
    /// and a child path is then attempted.
    ///
    /// Algorithm: sort by path length ascending (shorter = ancestor). For each path,
    /// keep it if no already-kept path is a prefix ancestor of it.
    /// </summary>
    internal static List<string> DeduplicatePaths(IReadOnlyList<string> paths)
    {
        var sorted = paths.OrderBy(p => p.Length).ToList();
        var result = new List<string>(sorted.Count);

        foreach (var path in sorted)
        {
            bool isDescendant = result.Any(ancestor =>
                path.StartsWith(
                    ancestor + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase));

            if (!isDescendant)
                result.Add(path);
        }

        return result;
    }
}
