using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FolderClean.Models;
using FolderClean.Services;
using FolderClean.Views;
using Microsoft.Win32;

namespace FolderClean.ViewModels;

public partial class MainViewModel : ObservableObject
{
    // ── State flags ──────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTreeVisible))]
    private bool _isEmptyState = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPauseVisible))]
    [NotifyPropertyChangedFor(nameof(IsResumeVisible))]
    [NotifyPropertyChangedFor(nameof(IsTreeInteractive))]
    [NotifyCanExecuteChangedFor(nameof(SendToRecycleBinCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeletePermanentlyCommand))]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isSpinnerVisible;

    // ── Status bar text ──────────────────────────────────────────────────────

    [ObservableProperty]
    private string _statusText = string.Empty;

    // ── Tree data ────────────────────────────────────────────────────────────

    /// <summary>Root-level FolderNode instances bound to TreeView.ItemsSource.</summary>
    [ObservableProperty]
    private ObservableCollection<FolderNode> _rootNodes = new();

    // ── Scan pause/resume ────────────────────────────────────────────────────

    /// <summary>
    /// ManualResetEventSlim starts in "set" (running) state.
    /// PauseScanCommand calls Reset() to pause; ResumeScanCommand calls Set() to resume.
    /// ScanService.ScanTree and ScanDeep call _pauseGate.Wait(token) at each folder.
    /// CRITICAL: token MUST be passed to Wait() — Wait() without token hangs forever on cancel-while-paused.
    /// </summary>
    private readonly ManualResetEventSlim _pauseGate = new ManualResetEventSlim(initialState: true);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPauseVisible))]
    [NotifyPropertyChangedFor(nameof(IsResumeVisible))]
    private bool _isPaused;

    // Pause button: visible while scanning and not paused
    public bool IsPauseVisible => IsScanning && !IsPaused;
    // Resume button: visible while scanning and paused
    public bool IsResumeVisible => IsScanning && IsPaused;

    // ── Sort state ───────────────────────────────────────────────────────────

    private string _activeSortProperty = nameof(FolderNode.DisplayName);
    private ListSortDirection _activeSortDirection = ListSortDirection.Ascending;

    // ── Scan state for deep pass ─────────────────────────────────────────────

    /// <summary>Node index from shallow pass — passed to ScanDeep for continuation.</summary>
    private Dictionary<string, FolderNode>? _nodeIndex;

    /// <summary>
    /// CancellationTokenSource for the active scan. Created fresh in BrowseFolderAsync
    /// each time a new scan starts. CancelScanCommand cancels this token.
    /// </summary>
    private CancellationTokenSource? _scanCts;

    // ── Delete state ─────────────────────────────────────────────────────────

    private CancellationTokenSource? _deleteCts;

    /// <summary>Last successfully opened folder path. Used by RescanCommand to re-scan without dialog.</summary>
    private string? _currentPath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTreeInteractive))]
    [NotifyPropertyChangedFor(nameof(IsDeleteProgressVisible))]
    [NotifyCanExecuteChangedFor(nameof(SendToRecycleBinCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeletePermanentlyCommand))]
    private bool _isDeleting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(SelectionSummaryText))]
    [NotifyCanExecuteChangedFor(nameof(SendToRecycleBinCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeletePermanentlyCommand))]
    private int _selectedCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectionSummaryText))]
    private long _selectedSizeBytes;

    /// <summary>
    /// After a completed batch, holds the list of results for ErrorDetailDialog.
    /// Null when no batch has been run yet or after Rescan resets state.
    /// </summary>
    private List<DeleteResult>? _lastDeleteResults;

    // ── Post-deletion rescan prompt state ────────────────────────────────────

    [ObservableProperty]
    private bool _isRescanPromptVisible;

    // ── Failed count for clickable error link ────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFailedCountVisible))]
    private int _failedCount;

    // ── Computed properties ──────────────────────────────────────────────────

    public bool IsTreeVisible => !IsEmptyState;

    /// <summary>
    /// Tree is interactive only when no scan is active and no deletion is running.
    /// Bound to TreeView.IsEnabled in XAML.
    /// </summary>
    public bool IsTreeInteractive => !IsScanning && !IsDeleting;

    public bool HasSelection => SelectedCount > 0;

    public bool IsDeleteProgressVisible => IsDeleting;

    /// <summary>
    /// True when FailedCount > 0; drives the Visibility of the "X failed" Hyperlink in XAML.
    /// </summary>
    public bool IsFailedCountVisible => FailedCount > 0;

    /// <summary>
    /// Selection summary shown in the toolbar/summary bar.
    /// Empty when nothing is selected.
    /// </summary>
    public string SelectionSummaryText => SelectedCount == 0
        ? string.Empty
        : $"{SelectedCount:N0} folder{(SelectedCount == 1 ? "" : "s")} selected \u2014 {FormatSize(SelectedSizeBytes)}";

    // ── Commands ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Opens the native folder picker dialog (UI thread only — ShowDialog is an STA call).
    /// Cancels any running scan first, then starts a new two-pass scan.
    /// CRITICAL: Call ShowDialog() BEFORE any await — RelayCommand invokes on UI thread,
    /// but await yields the thread. ShowDialog after await = potential non-STA thread crash.
    /// </summary>
    /// <summary>
    /// Cycles through System → Light → Dark → System.
    /// Updates App.Settings.ThemePreference, applies the theme immediately,
    /// saves settings (THEME-03: persists on toggle, not just on exit),
    /// and raises property changed for CurrentThemeLabel.
    /// </summary>
    [RelayCommand]
    private void CycleTheme()
    {
        App.Settings.ThemePreference = App.Settings.ThemePreference switch
        {
            ThemePreference.System => ThemePreference.Light,
            ThemePreference.Light  => ThemePreference.Dark,
            ThemePreference.Dark   => ThemePreference.System,
            _                      => ThemePreference.System
        };
        ThemeService.Apply(App.Settings.ThemePreference);
        SettingsService.Save(App.Settings);
        OnPropertyChanged(nameof(CurrentThemeLabel));
    }

    /// <summary>
    /// Displays the current theme mode in the toolbar toggle button.
    /// Updates when CycleThemeCommand runs.
    /// </summary>
    public string CurrentThemeLabel => App.Settings.ThemePreference.ToString();

    /// <summary>
    /// Entry point for session restore (SESS-02). Called from App.OnStartup
    /// after the window is shown. Does not show a folder picker dialog.
    /// Mirrors the setup steps from BrowseFolderAsync.
    /// </summary>
    public async void StartScanFromPath(string path)
    {
        _pauseGate.Set();
        _scanCts?.Cancel();
        _scanCts?.Dispose();

        _currentPath = path;
        App.Settings.LastPath = path;

        RootNodes.Clear();
        _nodeIndex = null;
        IsEmptyState = false;
        IsPaused = false;
        SelectedCount = 0;
        SelectedSizeBytes = 0;
        FailedCount = 0;
        IsRescanPromptVisible = false;
        _lastDeleteResults = null;

        _scanCts = new CancellationTokenSource();
        await StartScanAsync(path, _scanCts.Token);
    }

    [RelayCommand]
    private async Task BrowseFolderAsync()
    {
        // Cancel any running scan first (opening a new folder discards current scan).
        // Set the gate before cancelling so a paused scan can see the cancellation signal.
        _pauseGate.Set();
        _scanCts?.Cancel();
        _scanCts?.Dispose();

        // ShowDialog BEFORE any await (must run on UI thread / STA)
        var dialog = new OpenFolderDialog
        {
            Title = "Select a folder to scan",
            Multiselect = false
        };

        bool? result = dialog.ShowDialog();
        if (result != true) return;

        string selectedPath = dialog.FolderName;
        _currentPath = selectedPath;
        App.Settings.LastPath = selectedPath;  // SESS-01: persist last path

        // Reset state for new scan
        RootNodes.Clear();
        _nodeIndex = null;
        IsEmptyState = false;
        IsPaused = false;

        // Reset selection and delete state for new scan
        SelectedCount = 0;
        SelectedSizeBytes = 0;
        FailedCount = 0;
        IsRescanPromptVisible = false;
        _lastDeleteResults = null;

        _scanCts = new CancellationTokenSource();
        await StartScanAsync(selectedPath, _scanCts.Token);
    }

    [RelayCommand]
    private void CancelScan()
    {
        // Unblock a paused scan first so it can observe the cancellation token.
        _pauseGate.Set();
        _scanCts?.Cancel();
    }

    [RelayCommand]
    private void PauseScan()
    {
        _pauseGate.Reset(); // blocks the scan loop at next _pauseGate.Wait(token) call
        IsPaused = true;
        StatusText = "Scan paused.";
    }

    [RelayCommand]
    private void ResumeScan()
    {
        _pauseGate.Set(); // unblocks the scan loop
        IsPaused = false;
        StatusText = "Resuming scan...";
    }

    private bool CanSendToRecycleBin() => !IsScanning && !IsDeleting && HasSelection;

    [RelayCommand(CanExecute = nameof(CanSendToRecycleBin))]
    private async Task SendToRecycleBinAsync()
    {
        var paths = GetSelectedDeletablePaths();
        if (paths.Count == 0) return;
        long totalBytes = GetSelectedSizeBytes();
        await ExecuteDeleteBatchAsync(paths, sendToRecycleBin: true, totalBytes);
    }

    private bool CanDeletePermanently() => !IsScanning && !IsDeleting && HasSelection;

    [RelayCommand(CanExecute = nameof(CanDeletePermanently))]
    private async Task DeletePermanentlyAsync()
    {
        var paths = GetSelectedDeletablePaths();
        if (paths.Count == 0) return;
        long totalBytes = GetSelectedSizeBytes();

        // ShowDialog MUST run on UI thread. This method is invoked from UI thread via RelayCommand.
        var dialog = new ConfirmDeleteDialog(paths.Count, FormatSize(totalBytes))
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        if (dialog.ShowDialog() != true) return;

        await ExecuteDeleteBatchAsync(paths, sendToRecycleBin: false, totalBytes);
    }

    [RelayCommand]
    private void CancelDelete()
    {
        _deleteCts?.Cancel();
    }

    /// <summary>
    /// Dismisses the post-deletion Rescan/Skip prompt without rescanning.
    /// Bound to the Skip button that appears in the status bar after deletion.
    /// </summary>
    [RelayCommand]
    private void SkipRescan()
    {
        IsRescanPromptVisible = false;
        StatusText = string.Empty;
    }

    /// <summary>
    /// Re-scans the last opened folder without showing the Browse dialog.
    /// Bound to the Rescan button in the post-deletion status bar prompt.
    /// </summary>
    [RelayCommand]
    private async Task RescanAsync()
    {
        if (_currentPath is null) return;

        _pauseGate.Set();
        _scanCts?.Cancel();
        _scanCts?.Dispose();

        RootNodes.Clear();
        _nodeIndex = null;
        IsEmptyState = false;
        IsPaused = false;
        SelectedCount = 0;
        SelectedSizeBytes = 0;
        FailedCount = 0;
        IsRescanPromptVisible = false;
        _lastDeleteResults = null;

        _scanCts = new CancellationTokenSource();
        await StartScanAsync(_currentPath, _scanCts.Token);
    }

    [RelayCommand]
    private void ShowErrorDetails()
    {
        if (_lastDeleteResults is null) return;
        var failed = _lastDeleteResults.Where(r => !r.Success).ToList();
        if (failed.Count == 0) return;
        var dialog = new ErrorDetailDialog(failed)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        dialog.ShowDialog();
    }

    /// <summary>
    /// Launches a two-pass background directory scan.
    /// Progress&lt;T&gt; MUST be constructed here (on the UI thread) so it captures
    /// WPF's SynchronizationContext and auto-marshals callbacks to the UI thread.
    /// IncludeCancelCommand = true auto-generates StartScanCancelCommand.
    /// </summary>
    private async Task StartScanAsync(string rootPath, CancellationToken token)
    {
        IsEmptyState = false;
        IsScanning = true;
        IsSpinnerVisible = true;
        StatusText = "Scanning...";

        // CRITICAL: Progress<T> MUST be constructed on the UI thread (before Task.Run)
        // to capture WPF SynchronizationContext for automatic UI thread marshaling.
        var progress = new Progress<ScanProgressReport>(OnProgressReceived);

        try
        {
            // Pass 1: shallow scan (depth 3) — populates the tree immediately
            var (root, nodeIndex, deniedPaths) = await Task.Run(
                () => ScanService.ScanTree(rootPath, _pauseGate, progress, token, maxDepth: 3),
                token);

            _nodeIndex = nodeIndex;
            AddDeniedNodesToTree(deniedPaths);

            if (root is not null)
            {
                // Apply default sort (Name A-Z) after shallow pass
                ApplySortToAll(RootNodes);
            }

            // Pass 2: deep scan — fills in subtrees below depth 3
            if (!token.IsCancellationRequested && nodeIndex.Values.Any(n => n.HasUnscannedChildren))
            {
                StatusText = "Scanning deeper levels...";
                var (_, _, deepDenied) = await Task.Run(
                    () => ScanService.ScanDeep(nodeIndex, _pauseGate, progress, token),
                    token);
                AddDeniedNodesToTree(deepDenied);
            }
        }
        catch (OperationCanceledException)
        {
            StatusText = "Scan cancelled.";
            // Clear IsBeingScanned on all nodes — prevents "Scanning..." from staying forever
            if (_nodeIndex is not null)
                foreach (var node in _nodeIndex.Values)
                    node.IsBeingScanned = false;
        }
        catch (Exception ex)
        {
            StatusText = $"Scan error: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
            IsSpinnerVisible = false;
            IsPaused = false;
            _pauseGate.Set(); // ensure gate is unblocked for next scan
            _scanCts?.Dispose();
            _scanCts = null;
        }
    }

    /// <summary>
    /// Invoked on the UI thread (Progress&lt;T&gt; marshaling) for each scan progress report.
    ///
    /// Two modes:
    /// 1. NodeAdded report (report.IsNodeAdded = true): adds the new FolderNode to the correct
    ///    parent's Children collection. Safe because this runs on the UI thread.
    /// 2. Status report: updates StatusText in the status bar.
    /// </summary>
    private void OnProgressReceived(ScanProgressReport report)
    {
        // Mode 1: Tree node add (most common during scan)
        if (report.IsNodeAdded && report.NewNode is not null)
        {
            if (report.ParentNode is null)
            {
                // Root node
                RootNodes.Add(report.NewNode);
                report.NewNode.PropertyChanged += OnFolderNodePropertyChanged;
            }
            else
            {
                // Child node — ObservableCollection.Add() is safe here (UI thread)
                report.ParentNode.Children.Add(report.NewNode);
                report.NewNode.Parent = report.ParentNode;   // enable bubble-up propagation (Phase 3)
                report.NewNode.PropertyChanged += OnFolderNodePropertyChanged;

                // Apply active sort to the parent's Children view immediately so new
                // children appear in sorted position (not insertion order)
                var view = CollectionViewSource.GetDefaultView(report.ParentNode.Children);
                view.SortDescriptions.Clear();
                view.SortDescriptions.Add(new SortDescription(_activeSortProperty, _activeSortDirection));
            }

            // Spinner → first node transition
            if (IsSpinnerVisible)
                IsSpinnerVisible = false;

            return;
        }

        // Mode 2: Status report
        if (report.IsComplete)
        {
            StatusText = $"Scan complete \u2014 {report.FolderCount:N0} folders";
        }
        else
        {
            StatusText = $"Scanned {report.FolderCount:N0} folders...";
        }
    }

    /// <summary>
    /// Adds access-denied FolderNodes to the tree after each scan pass.
    /// Called on the UI thread immediately after awaiting Task.Run.
    /// Looks up each denied path's parent in _nodeIndex; if found, adds the node
    /// as a child (greyed out, lock icon) and wires PropertyChanged for selection tracking.
    /// </summary>
    private void AddDeniedNodesToTree(IReadOnlyList<string> deniedPaths)
    {
        if (_nodeIndex is null || deniedPaths.Count == 0) return;

        foreach (var path in deniedPaths)
        {
            var parentPath = System.IO.Path.GetDirectoryName(path);
            if (parentPath is null || !_nodeIndex.TryGetValue(parentPath, out var parentNode)) continue;

            var deniedNode = FolderNode.CreateDenied(path);
            parentNode.Children.Add(deniedNode);
            deniedNode.Parent = parentNode;
            deniedNode.PropertyChanged += OnFolderNodePropertyChanged;

            // Keep denied node in sorted position alongside regular children
            var view = CollectionViewSource.GetDefaultView(parentNode.Children);
            view.SortDescriptions.Clear();
            view.SortDescriptions.Add(new SortDescription(_activeSortProperty, _activeSortDirection));
        }
    }

    /// <summary>
    /// Runs the deletion batch on a background thread via Task.Run.
    /// Updates IsDeleting state, status bar progress, and posts results after completion.
    /// The tree is non-interactive while this runs (IsTreeInteractive = !IsDeleting).
    /// After completion:
    ///   - IsRescanPromptVisible = true  → XAML shows Rescan + Skip buttons
    ///   - FailedCount set               → XAML shows clickable "X failed" Hyperlink if > 0
    /// </summary>
    private async Task ExecuteDeleteBatchAsync(List<string> paths, bool sendToRecycleBin, long totalBytes)
    {
        IsDeleting = true;
        IsRescanPromptVisible = false;
        FailedCount = 0;
        IsSpinnerVisible = false;
        StatusText = $"Deleting 0 of {paths.Count} folders\u2026";

        // CRITICAL: Progress<T> MUST be constructed on the UI thread before Task.Run.
        _deleteCts = new CancellationTokenSource();
        var token = _deleteCts.Token;

        var progress = new Progress<DeleteProgressReport>(r =>
        {
            StatusText = $"Deleting {r.Completed} of {r.Total} folders\u2026";
        });

        List<DeleteResult> results;
        try
        {
            results = await Task.Run(
                () => DeleteService.DeleteBatch(paths, sendToRecycleBin, progress, token),
                token);
        }
        catch (OperationCanceledException)
        {
            results = new List<DeleteResult>();
        }
        catch (Exception ex)
        {
            results = new List<DeleteResult>();
            StatusText = $"Delete error: {ex.Message}";
            IsDeleting = false;
            _deleteCts.Dispose();
            _deleteCts = null;
            return;
        }
        finally
        {
            IsDeleting = false;
            _deleteCts?.Dispose();
            _deleteCts = null;
        }

        _lastDeleteResults = results;

        int succeeded = results.Count(r => r.Success);
        int failed = results.Count(r => !r.Success);

        // Set FailedCount so XAML Hyperlink becomes visible (IsFailedCountVisible = FailedCount > 0).
        FailedCount = failed;

        // Summary text: "Deleted X folders (Y freed)." — FailedCount Hyperlink in XAML handles " Z failed".
        StatusText = $"Deleted {succeeded} folder{(succeeded == 1 ? "" : "s")} ({FormatSize(totalBytes)} freed).";

        // Signal XAML to show Rescan + Skip interactive buttons (locked decision: post-delete prompt).
        IsRescanPromptVisible = true;

        // NotifyCanExecuteChanged so toolbar buttons re-enable correctly.
        SendToRecycleBinCommand.NotifyCanExecuteChanged();
        DeletePermanentlyCommand.NotifyCanExecuteChanged();
    }

    // ── Sorting ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Invoked by column header buttons. Parameter is the property name to sort by:
    /// "DisplayName", "RecursiveSizeBytes", "RecursiveFileCount", or "LastModified".
    ///
    /// Clicking the active sort column reverses direction (Ascending → Descending → Ascending).
    /// Clicking a different column resets to Ascending for that column.
    /// Applies SortDescription to every loaded Children collection view recursively
    /// (per-level sort — each node's children are sorted relative to their own siblings).
    /// </summary>
    [RelayCommand]
    private void Sort(string propertyName)
    {
        if (_activeSortProperty == propertyName)
        {
            // Toggle direction
            _activeSortDirection = _activeSortDirection == ListSortDirection.Ascending
                ? ListSortDirection.Descending
                : ListSortDirection.Ascending;
        }
        else
        {
            _activeSortProperty = propertyName;
            _activeSortDirection = ListSortDirection.Ascending;
        }

        // Apply to root level
        var rootView = CollectionViewSource.GetDefaultView(RootNodes);
        rootView.SortDescriptions.Clear();
        rootView.SortDescriptions.Add(new SortDescription(_activeSortProperty, _activeSortDirection));

        // Apply to every loaded node's Children collection (per-level sort)
        ApplySortToAll(RootNodes);
    }

    /// <summary>
    /// Recursively applies the active SortDescription to every node's Children view.
    /// Only recurses into nodes that have children already loaded (no lazy-load side effects).
    /// </summary>
    private void ApplySortToAll(IEnumerable<FolderNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.Children.Count == 0) continue;

            var view = CollectionViewSource.GetDefaultView(node.Children);
            view.SortDescriptions.Clear();
            view.SortDescriptions.Add(new SortDescription(_activeSortProperty, _activeSortDirection));

            // Recurse into loaded children
            ApplySortToAll(node.Children);
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Subscribed to each FolderNode's PropertyChanged event when the node is added to the tree.
    /// When IsChecked changes on any node:
    ///   1. Recalculate the global selection summary (SelectedCount, SelectedSizeBytes).
    ///   2. If the changed node has protected children that were skipped during propagation,
    ///      update the status bar with "X protected folders skipped" per the locked decision.
    /// </summary>
    private void OnFolderNodePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FolderNode.IsChecked)) return;

        UpdateSelectionSummary();

        // Locked decision: when a parent is checked and some children are protected,
        // show a status bar notice "X protected folders skipped".
        if (sender is FolderNode node && node.IsChecked == true && node.Children.Count > 0)
        {
            int skipped = node.Children.Count(c => !c.IsSelectable);
            if (skipped > 0)
                StatusText = $"{skipped} protected folder{(skipped == 1 ? "" : "s")} skipped";
        }
    }

    /// <summary>
    /// Walks all nodes in the tree and recomputes SelectedCount and SelectedSizeBytes.
    /// Only counts nodes where IsChecked == true AND IsSelectable (protects against edge cases
    /// where a protected node somehow ends up checked).
    /// </summary>
    private void UpdateSelectionSummary()
    {
        int count = 0;
        long bytes = 0;
        foreach (var node in GetAllNodes(RootNodes))
        {
            if (node.IsChecked == true && node.IsSelectable)
            {
                count++;
                bytes += node.RecursiveSizeBytes;
            }
        }
        SelectedCount = count;
        SelectedSizeBytes = bytes;
    }

    /// <summary>
    /// Recursive depth-first enumeration of all nodes in the tree.
    /// Used by UpdateSelectionSummary.
    /// </summary>
    private static IEnumerable<FolderNode> GetAllNodes(IEnumerable<FolderNode> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node;
            foreach (var child in GetAllNodes(node.Children))
                yield return child;
        }
    }

    /// <summary>
    /// Returns the deduplicated list of paths ready for deletion:
    /// all nodes where IsChecked == true AND IsSelectable.
    /// Deduplication of parent/child overlap is handled by DeleteService.DeduplicatePaths.
    /// </summary>
    private List<string> GetSelectedDeletablePaths()
    {
        return GetAllNodes(RootNodes)
            .Where(n => n.IsChecked == true && n.IsSelectable)
            .Select(n => n.Path)
            .ToList();
    }

    private long GetSelectedSizeBytes()
    {
        return GetAllNodes(RootNodes)
            .Where(n => n.IsChecked == true && n.IsSelectable)
            .Sum(n => n.RecursiveSizeBytes);
    }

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
}
