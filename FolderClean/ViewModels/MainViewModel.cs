using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FolderClean.ViewModels;

public partial class MainViewModel : ObservableObject
{
    // ── State flags ─────────────────────────────────────────────────────────

    /// <summary>True when no scan has been initiated. Controls empty-state visibility.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTreeVisible))]
    private bool _isEmptyState = true;

    /// <summary>True while a scan is running. Controls Cancel button visibility.</summary>
    [ObservableProperty]
    private bool _isScanning;

    /// <summary>True during the initialization phase before the first folder arrives.</summary>
    [ObservableProperty]
    private bool _isSpinnerVisible;

    // ── Status bar text ──────────────────────────────────────────────────────

    [ObservableProperty]
    private string _statusText = string.Empty;

    // ── Computed properties ──────────────────────────────────────────────────

    /// <summary>True once a scan has started. Drives tree area visibility (Phase 2).</summary>
    public bool IsTreeVisible => !IsEmptyState;

    // ── Commands ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Stub — Phase 2 will open the folder picker dialog here.
    /// The command must be present now so XAML binding compiles.
    /// </summary>
    [RelayCommand]
    private void BrowseFolder()
    {
        // TODO Phase 2: open FolderBrowserDialog, then call StartScan
    }

    /// <summary>
    /// Stub — Plan 02 of this phase wires the full async scan body.
    /// IncludeCancelCommand = true auto-generates StartScanCancelCommand.
    /// </summary>
    [RelayCommand(IncludeCancelCommand = true)]
    private async System.Threading.Tasks.Task StartScanAsync(
        string rootPath,
        System.Threading.CancellationToken token)
    {
        // TODO Plan 02: full implementation
        await System.Threading.Tasks.Task.CompletedTask;
    }
}
