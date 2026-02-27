namespace FolderClean.Models;

/// <summary>
/// Progress report fired by DeleteService for each folder deletion attempt.
/// Follows the same IProgress&lt;T&gt; pattern as ScanProgressReport (Phase 1).
/// Constructed on the background thread; consumed on the UI thread via Progress&lt;T&gt; marshaling.
/// </summary>
/// <param name="Completed">Number of folders processed so far (including failures).</param>
/// <param name="Total">Total number of folders in the deletion batch.</param>
/// <param name="CurrentPath">Path currently being deleted (for status bar display).</param>
public sealed record DeleteProgressReport(
    int Completed,
    int Total,
    string CurrentPath);
