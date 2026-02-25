namespace FolderClean.Models;

/// <summary>
/// Immutable snapshot of scan state reported from the background thread to the UI thread
/// via IProgress&lt;ScanProgressReport&gt;. Constructed on the background thread;
/// consumed on the UI thread by MainViewModel.OnProgressReceived.
/// </summary>
public sealed record ScanProgressReport(
    /// <summary>Total number of folders enumerated so far.</summary>
    int FolderCount,

    /// <summary>Accumulated size in bytes of all files in enumerated folders (non-recursive per folder).</summary>
    long TotalBytes,

    /// <summary>Full path of the directory being processed at the time this report was generated.</summary>
    string CurrentPath,

    /// <summary>
    /// True only on the final report emitted after enumeration is fully complete.
    /// The ViewModel uses this to switch from counter text to summary text.
    /// </summary>
    bool IsComplete = false
);
