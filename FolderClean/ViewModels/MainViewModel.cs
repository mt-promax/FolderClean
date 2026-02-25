using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FolderClean.Models;
using FolderClean.Services;

namespace FolderClean.ViewModels;

public partial class MainViewModel : ObservableObject
{
    // ── State flags ─────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTreeVisible))]
    private bool _isEmptyState = true;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isSpinnerVisible;

    // ── Status bar text ──────────────────────────────────────────────────────

    [ObservableProperty]
    private string _statusText = string.Empty;

    // ── Denied paths collected during last scan ──────────────────────────────

    private IReadOnlyList<string> _lastDeniedPaths = Array.Empty<string>();

    // ── Computed properties ──────────────────────────────────────────────────

    public bool IsTreeVisible => !IsEmptyState;

    // ── Commands ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Stub — Phase 2 opens folder picker dialog then calls StartScanAsync.
    /// </summary>
    [RelayCommand]
    private void BrowseFolder()
    {
        // TODO Phase 2: open FolderBrowserDialog, then invoke StartScanCommand.Execute(selectedPath)
    }

    /// <summary>
    /// Launches a background directory scan.
    /// Progress&lt;T&gt; MUST be constructed here (on the UI thread) so it captures
    /// WPF's SynchronizationContext and auto-marshals callbacks to the UI thread.
    /// IncludeCancelCommand = true auto-generates StartScanCancelCommand.
    /// </summary>
    [RelayCommand(IncludeCancelCommand = true)]
    private async Task StartScanAsync(string rootPath, CancellationToken token)
    {
        IsEmptyState = false;
        IsScanning = true;
        IsSpinnerVisible = true;
        StatusText = "Initializing scan...";
        _lastDeniedPaths = Array.Empty<string>();

        // CRITICAL: Progress<T> constructed on the UI thread here.
        // Do NOT move this inside Task.Run — it must capture WPF SynchronizationContext.
        var progress = new Progress<ScanProgressReport>(OnProgressReceived);

        try
        {
            var result = await Task.Run(
                () => ScanService.Scan(rootPath, progress, token),
                token);

            _lastDeniedPaths = result.DeniedPaths;
        }
        catch (OperationCanceledException)
        {
            StatusText = "Scan cancelled.";
        }
        catch (Exception ex)
        {
            StatusText = $"Scan error: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
            IsSpinnerVisible = false;
        }
    }

    /// <summary>
    /// Invoked on the UI thread (via Progress&lt;T&gt; marshaling) for each progress report.
    /// Handles the spinner-to-counter transition and the final completion summary.
    /// </summary>
    private void OnProgressReceived(ScanProgressReport report)
    {
        // Spinner-to-counter transition:
        // Spinner is shown until the first folder arrives (FolderCount >= 1).
        if (report.FolderCount >= 1 && IsSpinnerVisible)
        {
            IsSpinnerVisible = false;
        }

        if (report.IsComplete)
        {
            StatusText = $"Scan complete \u2014 {report.FolderCount:N0} folders, {FormatSize(report.TotalBytes)}";
        }
        else
        {
            StatusText = $"Scanned {report.FolderCount:N0} folders...";
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static string FormatSize(long bytes)
    {
        return bytes switch
        {
            < 1_024 => $"{bytes} B",
            < 1_048_576 => $"{bytes / 1_024.0:F1} KB",
            < 1_073_741_824 => $"{bytes / 1_048_576.0:F1} MB",
            _ => $"{bytes / 1_073_741_824.0:F2} GB"
        };
    }

    /// <summary>
    /// Builds a list of FolderNode instances from a completed ScanResult.
    /// Called after StartScanAsync completes. Phase 2 will wire this into
    /// the TreeView ItemsSource; in Phase 1 it confirms the safety layer fires.
    ///
    /// For each denied path from the scan result, creates a FolderNode with
    /// IsAccessDenied = true (SAFE-02 visible indicator).
    /// For each normal path, creates a FolderNode and SafetyService evaluates
    /// IsProtected at creation time (SAFE-01 layer 1).
    /// </summary>
    internal static IReadOnlyList<FolderNode> BuildFolderNodes(
        IEnumerable<string> scannedPaths,
        IEnumerable<string> deniedPaths)
    {
        var nodes = new List<FolderNode>();

        foreach (var path in scannedPaths)
            nodes.Add(FolderNode.Create(path));

        foreach (var denied in deniedPaths)
            nodes.Add(FolderNode.CreateDenied(denied));

        return nodes;
    }
}
