using CommunityToolkit.Mvvm.ComponentModel;
using FolderClean.Services;

namespace FolderClean.Models;

/// <summary>
/// ViewModel for a single folder in the tree view.
/// Populated by the scan engine and consumed by Phase 2's TreeView ItemsSource.
///
/// Phase 1 establishes the model shape and protection/access-denied flags.
/// Phase 2 adds Children collection and tree binding.
/// Phase 3 adds IsChecked / tri-state selection.
/// </summary>
public partial class FolderNode : ObservableObject
{
    // ── Identity ─────────────────────────────────────────────────────────────

    /// <summary>Full normalized path, e.g. "C:\Users\bob\Documents\Projects".</summary>
    public required string Path { get; init; }

    /// <summary>Display name shown in tree — last path segment only.</summary>
    public string DisplayName => System.IO.Path.GetFileName(Path)
                                 ?? Path; // Fallback for drive roots like "C:\"

    // ── Size data (populated progressively during scan) ───────────────────────

    /// <summary>Total size in bytes of direct files in this folder (non-recursive).</summary>
    [ObservableProperty]
    private long _sizeBytes;

    /// <summary>Human-readable size string, e.g. "48.2 MB". Updated when SizeBytes changes.</summary>
    [ObservableProperty]
    private string _sizeDisplay = string.Empty;

    // ── Protection state (SAFE-01) ────────────────────────────────────────────

    /// <summary>
    /// True if this exact path is on the SafetyService denylist.
    /// Set once during tree population; immutable thereafter.
    /// When true: checkbox is disabled and grayed out.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectable))]
    [NotifyPropertyChangedFor(nameof(ProtectionTooltip))]
    private bool _isProtected;

    // ── Access-denied state (SAFE-02) ─────────────────────────────────────────

    /// <summary>
    /// True if the scan could not enumerate this folder due to UnauthorizedAccessException.
    /// When true: node appears in the tree with a warning indicator; checkbox is disabled.
    /// Node is NOT hidden — it must be visible per CONTEXT.md locked decision.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectable))]
    [NotifyPropertyChangedFor(nameof(ProtectionTooltip))]
    private bool _isAccessDenied;

    // ── Computed state ────────────────────────────────────────────────────────

    /// <summary>
    /// A node is selectable only when it is neither protected nor access-denied.
    /// Phase 3 binds the checkbox IsEnabled to this property.
    /// </summary>
    public bool IsSelectable => !IsProtected && !IsAccessDenied;

    /// <summary>
    /// Tooltip text explaining why a folder cannot be selected.
    /// Empty string when the folder is selectable (no tooltip shown).
    /// </summary>
    public string ProtectionTooltip => (IsProtected, IsAccessDenied) switch
    {
        (true, _) => "This folder is a protected system path and cannot be deleted.",
        (_, true) => "Access was denied to this folder during scan.",
        _         => string.Empty
    };

    // ── Factory methods ───────────────────────────────────────────────────────

    /// <summary>
    /// Creates a FolderNode and immediately evaluates its protection status
    /// against the SafetyService denylist.
    /// </summary>
    public static FolderNode Create(string path, long sizeBytes = 0)
    {
        return new FolderNode
        {
            Path = SafetyService.Normalize(path),
            SizeBytes = sizeBytes,
            SizeDisplay = FormatSize(sizeBytes),
            IsProtected = SafetyService.IsProtected(path),
            IsAccessDenied = false
        };
    }

    /// <summary>
    /// Creates a FolderNode in the access-denied state.
    /// Used when ScanService reports a path in ScanResult.DeniedPaths.
    /// </summary>
    public static FolderNode CreateDenied(string path)
    {
        return new FolderNode
        {
            Path = SafetyService.Normalize(path),
            SizeBytes = 0,
            SizeDisplay = string.Empty,
            IsProtected = false,
            IsAccessDenied = true
        };
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        0               => string.Empty,
        < 1_024         => $"{bytes} B",
        < 1_048_576     => $"{bytes / 1_024.0:F1} KB",
        < 1_073_741_824 => $"{bytes / 1_048_576.0:F1} MB",
        _               => $"{bytes / 1_073_741_824.0:F2} GB"
    };
}
