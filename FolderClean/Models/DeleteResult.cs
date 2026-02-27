namespace FolderClean.Models;

/// <summary>
/// Outcome of a single folder deletion attempt.
/// Produced by DeleteService and collected into a List&lt;DeleteResult&gt;
/// that MainViewModel displays in the ErrorDetailDialog after the batch completes.
/// </summary>
/// <param name="Path">Full path of the folder that was attempted.</param>
/// <param name="Success">True if the folder was deleted (Recycle Bin or permanent).</param>
/// <param name="ErrorMessage">Error description if Success is false; null if successful.</param>
public sealed record DeleteResult(
    string Path,
    bool Success,
    string? ErrorMessage);
