using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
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

    // ── Tree structure ────────────────────────────────────────────────────────

    [ObservableProperty]
    private ObservableCollection<FolderNode> _children = new();

    /// <summary>
    /// True when this node has subdirectories that were not scanned
    /// in the initial shallow pass (depth limit reached). Used to correctly compute
    /// IsLeaf — a node is not a leaf if it has unscanned children even if Children is empty.
    /// </summary>
    private bool _hasUnscannedChildren;

    // ── Recursive totals (set by ScanService depth-first walk) ───────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeDisplay))]
    private long _recursiveSizeBytes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileCountDisplay))]
    private int _recursiveFileCount;

    /// <summary>Direct (non-recursive) file count for this directory level only.</summary>
    [ObservableProperty]
    private int _ownFileCount;

    // ── Metadata ──────────────────────────────────────────────────────────────

    [ObservableProperty]
    private DateTime _lastModified;

    // ── Tree UI state ─────────────────────────────────────────────────────────

    /// <summary>Two-way bound to TreeViewItem.IsExpanded.</summary>
    [ObservableProperty]
    private bool _isExpanded;

    /// <summary>
    /// True while ScanService is computing this node's subtree.
    /// Drives "Scanning..." placeholder in SizeDisplay and FileCountDisplay.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeDisplay))]
    [NotifyPropertyChangedFor(nameof(FileCountDisplay))]
    private bool _isBeingScanned;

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

    // ── Selection state (Phase 3) ─────────────────────────────────────────────

    private bool _isUpdating;
    private FolderNode? _parent;
    private bool? _isChecked = false;

    /// <summary>
    /// Parent reference for bubble-up tri-state propagation.
    /// Set by MainViewModel when a node is added to the tree.
    /// Null for root-level nodes.
    /// </summary>
    public FolderNode? Parent
    {
        get => _parent;
        internal set => _parent = value;
    }

    /// <summary>
    /// Tri-state selection: true=checked, false=unchecked, null=indeterminate.
    /// Bound to CheckBox.IsChecked with IsThreeState="True" in MainWindow.xaml.
    /// Setter: propagates down to selectable children and bubbles up to parent.
    /// Protected/access-denied nodes: setter is a no-op (IsSelectable is false).
    /// NOTE: null (indeterminate) is NEVER propagated downward — only true/false push down.
    /// null is a computed state that only propagates upward via UpdateCheckStateFromChildren.
    /// </summary>
    public bool? IsChecked
    {
        get => _isChecked;
        set
        {
            if (!IsSelectable) return;   // protected/denied nodes cannot be selected
            if (_isUpdating) return;     // reentrancy guard: prevents infinite loop
            _isUpdating = true;

            try
            {
                _isChecked = value;
                OnPropertyChanged(nameof(IsChecked));

                // Push true/false downward to selectable children.
                // Never propagate null downward — null is a computed parent state only.
                if (value is not null)
                {
                    foreach (var child in Children)
                    {
                        if (child.IsSelectable)
                            child.IsChecked = value;
                    }
                }

                // Bubble up — parent recomputes its own state from all children.
                _parent?.UpdateCheckStateFromChildren();
            }
            finally
            {
                _isUpdating = false;
            }
        }
    }

    /// <summary>
    /// Called by a child node when its IsChecked changes.
    /// Recomputes this node's IsChecked based on all selectable children's states.
    /// If all selectable children are checked → true.
    /// If none are checked → false.
    /// If mixed → null (indeterminate).
    /// If there are no selectable children → null (all protected).
    /// Bubbles further up to this node's own parent.
    /// </summary>
    internal void UpdateCheckStateFromChildren()
    {
        if (_isUpdating) return;

        var selectable = Children.Where(c => c.IsSelectable).ToList();

        _isChecked = selectable.Count == 0
            ? null                                           // all children protected
            : selectable.All(c => c.IsChecked == true)
                ? true
                : selectable.All(c => c.IsChecked == false)
                    ? (bool?)false
                    : null;                                  // mixed

        OnPropertyChanged(nameof(IsChecked));
        _parent?.UpdateCheckStateFromChildren();             // bubble further up
    }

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

    // ── Display properties (computed — update automatically via NotifyPropertyChangedFor) ──

    /// <summary>Human-readable recursive size, or "Scanning..." while computing.</summary>
    public string SizeDisplay => IsBeingScanned ? "Scanning..." : FormatSize(RecursiveSizeBytes);

    /// <summary>Recursive file count formatted with thousands separator, or "Scanning...".</summary>
    public string FileCountDisplay => IsBeingScanned ? "Scanning..." : RecursiveFileCount.ToString("N0");

    /// <summary>Last modified date/time in short format, or empty if not yet set.</summary>
    public string LastModifiedDisplay => LastModified == default ? string.Empty : LastModified.ToString("g");

    /// <summary>Human-readable type label shown in the Type column.</summary>
    public string TypeDisplay => "Folder";

    /// <summary>
    /// True when this node has no subfolders at all (not just unloaded ones).
    /// WPF TreeViewItem hides the expand toggle automatically when HasItems is false.
    /// HasItems is false when Children is empty — this property tracks the same state
    /// for explicit binding if needed.
    /// </summary>
    public bool IsLeaf => Children.Count == 0 && !_hasUnscannedChildren;

    // ── Internal accessors ────────────────────────────────────────────────────

    /// <summary>
    /// Set by ScanService when this node has subdirectories that were not scanned
    /// in the initial shallow pass (depth limit reached). Used to correctly compute
    /// IsLeaf — a node is not a leaf if it has unscanned children even if Children is empty.
    /// </summary>
    /// <summary>
    /// Parameterless constructor: subscribes to Children.CollectionChanged so that
    /// IsLeaf fires PropertyChanged when the scan engine adds child nodes.
    /// Required because IsLeaf = Children.Count == 0, which changes dynamically.
    /// </summary>
    public FolderNode()
    {
        _children.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsLeaf));
    }

    internal bool HasUnscannedChildren
    {
        get => _hasUnscannedChildren;
        set
        {
            _hasUnscannedChildren = value;
            OnPropertyChanged(nameof(IsLeaf));
        }
    }

    // ── Factory methods ───────────────────────────────────────────────────────

    /// <summary>
    /// Creates a FolderNode and immediately evaluates its protection status
    /// against the SafetyService denylist.
    /// </summary>
    public static FolderNode Create(string path, long sizeBytes = 0)
    {
        DateTime lastModified = default;
        try { lastModified = Directory.GetLastWriteTime(path); } catch { }

        return new FolderNode
        {
            Path = SafetyService.Normalize(path),
            SizeBytes = sizeBytes,
            IsProtected = SafetyService.IsProtected(path),
            IsAccessDenied = false,
            LastModified = lastModified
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
            IsProtected = false,
            IsAccessDenied = true
        };
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        0               => "0 B",
        < 1_024         => $"{bytes} B",
        < 1_048_576     => $"{bytes / 1_024.0:F1} KB",
        < 1_073_741_824 => $"{bytes / 1_048_576.0:F1} MB",
        _               => $"{bytes / 1_073_741_824.0:F2} GB"
    };
}
