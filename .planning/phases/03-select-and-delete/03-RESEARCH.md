# Phase 3: Select & Delete - Research

**Researched:** 2026-02-26
**Domain:** WPF tri-state checkbox selection, Shell deletion API (Recycle Bin + permanent), batch async deletion with progress and error collection
**Confidence:** HIGH

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**Selection mechanics**
- When a parent is checked and some children are protected (system paths, access denied): skip protected children silently (they stay unchecked with greyed lock icon), parent becomes indeterminate, and a status bar notice reads "X protected folders skipped"
- No select-all gesture — no Ctrl+A, no "Select All" button. Users check folders explicitly. (Safety default: prevents accidental mass deletion.)
- Space bar toggles the checkbox on the focused tree node (standard keyboard behavior; arrow keys navigate)
- The summary bar (folder count + size) counts only deletable selections — protected children excluded from the number

**Delete action UX**
- Delete actions are available in two places: toolbar buttons AND right-click context menu on tree nodes
- Two distinct actions: "Send to Recycle Bin" and "Delete Permanently"
- Permanent delete confirmation dialog: shows total folder count + total combined size + "This cannot be undone. Are you sure?" + Yes/No. Does NOT list individual folder names.
- Cancellation: once deletion starts, a Cancel button replaces the delete buttons. Already-deleted folders stay deleted; remaining folders are skipped. Results show what completed before cancel.
- During deletion: status bar shows a progress bar and "Deleting X of Y folders…" counter. Tree is non-interactive while deletion runs.

**Post-delete tree state**
- After deletion completes (or is cancelled): a prompt appears offering "Rescan" or "Skip" — user chooses whether to rescan the same root or leave the tree as-is
- Results shown in status bar: "Deleted X folders (Y GB freed). Z failed." Minimal, non-disruptive.
- No live tree mutations during deletion (nodes do not disappear one-by-one as folders are deleted)

**Error handling**
- Auto-retry once on failure before reporting a folder as failed
- Error location: status bar summary only — "X failed" text after completion
- Error details: clicking the "X failed" text opens a modal listing each failed folder's path and error reason (e.g., "Access denied", "File in use")
- Recycle Bin failures and permanent delete failures use the same reporting pattern — same UI, different error reason text

### Claude's Discretion
- Exact visual design of toolbar buttons (icons, labels, layout)
- Right-click context menu structure and any additional items
- Checkbox and tri-state visual rendering within WPF TreeView
- Exact animation or transition when deletion progress starts
- Recycle Bin API choice (IFileOperation COM vs SHFileOperation vs Shell32 wrapper)

### Deferred Ideas (OUT OF SCOPE)
- None — discussion stayed within phase scope
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| SELC-01 | User can select multiple folders via checkboxes in the tree view | Tri-state CheckBox in HierarchicalDataTemplate bound to `bool? IsChecked` on FolderNode; IsEnabled bound to IsSelectable |
| SELC-02 | Checking a parent folder checks all its children; unchecking a child marks the parent as indeterminate (tri-state) | Propagation pattern: setter calls UpdateChildren() + UpdateParent(); reentrancy guard prevents cycle; `bool?` is null = indeterminate |
| SELC-03 | A summary bar shows total selected folder count and combined size to be freed | MainViewModel aggregates checked nodes; `SelectedCount` + `SelectedSizeBytes` derived by walking the tree on each IsChecked change |
| DELT-01 | User can send selected folders to the Recycle Bin | `Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory()` with `RecycleOption.SendToRecycleBin`; requires adding Microsoft.VisualBasic NuGet |
| DELT-02 | User can permanently delete selected folders | Same API with `RecycleOption.DeletePermanently`; or `Directory.Delete(path, recursive: true)` with fallback |
| DELT-03 | Before permanent delete, a confirmation dialog appears requiring explicit approval | Simple `Window` with `ShowDialog()` returning `bool?`; no library needed |
| DELT-04 | Progress indicator is shown per folder during deletion | Same `IProgress<T>` + `Progress<T>` pattern from Phase 1/2; existing status bar ProgressBar reused |
| DELT-05 | Deletion errors never pause or abort the process — all collected and shown in results summary | Try/catch per folder inside Task.Run loop; collect `DeleteResult` records; retry once before marking failed |
</phase_requirements>

---

## Summary

Phase 3 adds three major capabilities on top of the Phase 2 tree: checkbox-based multi-selection with tri-state propagation, a batch deletion engine, and a results reporting UI. All three are well-understood WPF + .NET patterns with solid official documentation — no experimental APIs or third-party control libraries are required.

The most technically nuanced part is the tri-state checkbox propagation. WPF's built-in `CheckBox` supports a nullable bool `IsChecked` when `IsThreeState="True"`, which maps cleanly to `bool? IsChecked` on `FolderNode`. The propagation logic (parent-to-children and child-to-parent) must be hand-written in the model — WPF does not do this automatically — but the pattern is well-established and the implementation is under 30 lines. A reentrancy guard flag is required to prevent the setter from triggering in an infinite loop when updating children triggers the parent setter.

For deletion, `Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory()` is the recommended approach. It is a first-party .NET API available in .NET 9 via the `Microsoft.VisualBasic` assembly (included via `<UseWPF>true</UseWPF>` for WPF projects — no additional NuGet needed for WPF targets), supports `RecycleOption.SendToRecycleBin` and `RecycleOption.DeletePermanently` cleanly, and surfaces typed exceptions (`IOException`, `SecurityException`, `PathTooLongException`). The known edge case is that Recycle Bin behavior is undefined on exFAT/FAT32 drives and network shares — the strategy is to catch the failure and report it as "Recycle Bin not supported on this drive" rather than silently deleting permanently. SHFileOperation is the older Windows API alternative; IFileOperation COM is the modern Windows Vista+ replacement, but both require P/Invoke boilerplate that `Microsoft.VisualBasic.FileIO` wraps cleanly.

**Primary recommendation:** Use `bool? IsChecked` on FolderNode with hand-written propagation for tri-state selection; use `Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory()` for both delete modes; reuse the existing `IProgress<T>` + `Task.Run` + `CancellationToken` pattern from Phase 1/2 for the deletion loop.

---

## Standard Stack

### Core

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| WPF CheckBox (built-in) | .NET 9 / WPF | Tri-state checkbox with `IsThreeState="True"` | Native WPF; no extra dep; `IsChecked` binds to `bool?` directly |
| Microsoft.VisualBasic.FileIO | .NET 9 (built-in) | `DeleteDirectory()` with `RecycleOption` enum | Official .NET API; wraps SHFileOperation; RecycleBin + permanent in one call |
| CommunityToolkit.Mvvm 8.3.2 | 8.3.2 (already pinned) | `[RelayCommand]`, `[ObservableProperty]` for new commands/properties | Already in project; same version; no upgrade |
| System.Windows.Window | .NET 9 WPF | `ShowDialog()` for confirmation dialog | Native WPF modal pattern; no third-party needed |

### Supporting

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| IProgress\<T\> + Progress\<T\> | .NET 9 | Per-folder deletion progress reporting | Same pattern as Phase 1/2 scan; constructed on UI thread before Task.Run |
| CancellationTokenSource | .NET 9 | Cancel in-progress batch deletion | Same pattern as Phase 1/2 scan cancellation |

### Alternatives Considered

| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Microsoft.VisualBasic.FileIO | SHFileOperation P/Invoke directly | P/Invoke needs SHFILEOPSTRUCT marshaling, null-delimited path strings, FOF_ flags — 60+ lines vs 1 line |
| Microsoft.VisualBasic.FileIO | IFileOperation COM interop | Modern API but requires full COM interop declarations — 100+ lines boilerplate vs 1 line |
| Window.ShowDialog() | mvvm-dialogs library (FantasticFiasco) | Extra dependency; overkill for one simple confirmation dialog |
| Hand-written tri-state propagation | Telerik/Syncfusion TreeView controls | Third-party UI controls add cost/license concerns; native WPF is sufficient |

**No additional NuGet packages required for this phase.** `Microsoft.VisualBasic.FileIO` is part of `Microsoft.VisualBasic.Core.dll` which ships with the .NET 9 runtime and is accessible in WPF projects. If needed for non-WPF targets, the `Microsoft.VisualBasic` NuGet package (v10.3.0) adds it.

**Verification:** For WPF projects (.NET 9), `using Microsoft.VisualBasic.FileIO;` resolves without any additional `<PackageReference>`. Confirmed via official docs: Microsoft.VisualBasic.Core.dll is included in the WPF workload.

---

## Architecture Patterns

### Recommended Project Structure Changes

```
FolderClean/
├── Models/
│   └── FolderNode.cs          # Add: bool? IsChecked, propagation logic, Parent ref
├── Services/
│   ├── SafetyService.cs       # Existing — FilterSafePaths() used as Layer 2 before delete
│   └── DeleteService.cs       # NEW: batch deletion loop, retry, result collection
├── Models/
│   └── DeleteResult.cs        # NEW: per-folder outcome record (Path, Success, ErrorMessage)
├── ViewModels/
│   └── MainViewModel.cs       # Add: selection summary props, delete commands, delete state
├── Views/
│   ├── ConfirmDeleteDialog.xaml      # NEW: simple Yes/No permanent delete confirmation
│   ├── ConfirmDeleteDialog.xaml.cs   # NEW: minimal code-behind (set DialogResult)
│   └── ErrorDetailDialog.xaml        # NEW: modal list of failed paths + error reasons
│   └── ErrorDetailDialog.xaml.cs     # NEW: minimal code-behind
└── MainWindow.xaml            # Modify: add checkbox column, toolbar buttons, summary bar, context menu
```

### Pattern 1: Tri-State CheckBox — Nullable Bool Propagation

**What:** `bool? IsChecked` on `FolderNode` with a custom setter that pushes down to children and bubbles up to parent. WPF `CheckBox` with `IsThreeState="True"` binds to this property directly.

**When to use:** Always — this is the only correct WPF pattern for tree checkbox propagation.

**Key rules:**
- `true` = checked (all children checked)
- `false` = unchecked (no children checked)
- `null` = indeterminate (some children checked, some not)
- Protected/access-denied nodes are skipped when propagating downward; parent becomes indeterminate, NOT checked.
- A boolean reentrancy guard (`_isUpdating`) prevents the parent setter from looping when children update.

**Parent reference:** `FolderNode` needs a `WeakReference<FolderNode>?` or nullable `FolderNode? Parent` to walk upward. Use nullable (not WeakReference) — tree nodes are alive as long as the tree is alive.

```csharp
// Source: well-established WPF MVVM pattern (Telerik docs, MS Learn examples)
// FolderNode.cs additions for Phase 3

private bool _isUpdating;
private FolderNode? _parent;
private bool? _isChecked = false;

/// <summary>
/// Parent reference used for bubble-up tri-state propagation.
/// Set by ScanService/ViewModel when the node is added to the tree.
/// Null for root-level nodes.
/// </summary>
public FolderNode? Parent
{
    get => _parent;
    internal set => _parent = value;
}

/// <summary>
/// Tri-state selection: true=checked, false=unchecked, null=indeterminate.
/// Bound to CheckBox.IsChecked with IsThreeState="True".
/// Setter propagates down to children and bubbles up to parent.
/// Protected/access-denied nodes are ALWAYS false — setter is a no-op when !IsSelectable.
/// </summary>
public bool? IsChecked
{
    get => _isChecked;
    set
    {
        // Protected nodes are never selectable — silently ignore
        if (!IsSelectable) return;

        // Reentrancy guard: updating children triggers their setters,
        // which in turn call UpdateParent() — without the guard this loops.
        if (_isUpdating) return;
        _isUpdating = true;

        try
        {
            // Coerce indeterminate to false when user explicitly clicks
            // (user never sets null via checkbox — only propagation does)
            _isChecked = value;
            OnPropertyChanged(nameof(IsChecked));

            // Push down to selectable children (skip protected ones)
            if (value != null) // null = programmatic only; don't propagate indeterminate downward
            {
                foreach (var child in Children)
                {
                    if (child.IsSelectable)
                        child.IsChecked = value;
                }
            }

            // Bubble up — tell parent to recompute its state
            _parent?.UpdateCheckStateFromChildren();
        }
        finally
        {
            _isUpdating = false;
        }
    }
}

/// <summary>
/// Called by children when their IsChecked changes.
/// Recomputes this node's IsChecked from its children's states.
/// </summary>
internal void UpdateCheckStateFromChildren()
{
    if (_isUpdating) return;

    var selectableChildren = Children.Where(c => c.IsSelectable).ToList();
    if (selectableChildren.Count == 0)
    {
        // All children protected — become indeterminate
        _isChecked = null;
    }
    else if (selectableChildren.All(c => c.IsChecked == true))
    {
        _isChecked = true;
    }
    else if (selectableChildren.All(c => c.IsChecked == false))
    {
        _isChecked = false;
    }
    else
    {
        _isChecked = null; // mixed
    }

    OnPropertyChanged(nameof(IsChecked));
    _parent?.UpdateCheckStateFromChildren(); // bubble further
}
```

**XAML binding (inside HierarchicalDataTemplate):**
```xml
<!-- Source: WPF official CheckBox IsThreeState documentation -->
<CheckBox IsChecked="{Binding IsChecked, Mode=TwoWay}"
          IsThreeState="True"
          IsEnabled="{Binding IsSelectable}"
          VerticalAlignment="Center"
          Margin="0,0,4,0" />
```

### Pattern 2: Deletion Loop — Async Batch with Per-Item Error Collection

**What:** Each folder is deleted individually inside a `Task.Run` loop. Exceptions are caught per-folder, stored in a `DeleteResult` record list, and never re-thrown. Cancellation is honored between folders.

**When to use:** All batch deletion operations.

```csharp
// Source: standard .NET IProgress<T>/CancellationToken pattern (as established in Phase 1/2)
// DeleteService.cs

public sealed record DeleteResult(string Path, bool Success, string? ErrorMessage);

public static class DeleteService
{
    public static List<DeleteResult> DeleteBatch(
        IReadOnlyList<string> paths,
        bool sendToRecycleBin,
        IProgress<DeleteProgressReport> progress,
        CancellationToken token)
    {
        var results = new List<DeleteResult>();
        int completed = 0;

        foreach (var path in paths)
        {
            token.ThrowIfCancellationRequested();

            DeleteResult result = TryDeleteWithRetry(path, sendToRecycleBin);
            results.Add(result);
            completed++;

            progress.Report(new DeleteProgressReport(completed, paths.Count, path));
        }

        return results;
    }

    private static DeleteResult TryDeleteWithRetry(string path, bool sendToRecycleBin)
    {
        for (int attempt = 0; attempt < 2; attempt++) // try once, retry once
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
                    FileSystem.DeleteDirectory(
                        path,
                        UIOption.OnlyErrorDialogs,
                        RecycleOption.DeletePermanently);
                }
                return new DeleteResult(path, true, null);
            }
            catch (Exception ex) when (attempt == 0)
            {
                // Retry once — swallow first attempt
                Thread.Sleep(100); // brief pause before retry
            }
            catch (Exception ex)
            {
                return new DeleteResult(path, false, ex.Message);
            }
        }
        return new DeleteResult(path, false, "Unknown error after retry");
    }
}
```

### Pattern 3: Confirmation Dialog — Simple ShowDialog

**What:** A minimal `Window` with Yes/No buttons that sets `DialogResult` in code-behind. The ViewModel creates it and calls `ShowDialog()` on the UI thread.

**When to use:** Before permanent delete only (Recycle Bin delete needs no confirmation per locked decisions).

```csharp
// Views/ConfirmDeleteDialog.xaml.cs — entire code-behind
public partial class ConfirmDeleteDialog : Window
{
    public ConfirmDeleteDialog(int folderCount, string totalSize)
    {
        InitializeComponent();
        FolderCountText.Text = $"{folderCount:N0} folder{(folderCount == 1 ? "" : "s")}";
        TotalSizeText.Text = totalSize;
    }

    private void Yes_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void No_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}

// MainViewModel — calling the dialog (MUST be on UI thread, so not inside Task.Run)
private async Task DeletePermanentlyAsync()
{
    var selectedPaths = GetSelectedDeletablePaths();
    if (selectedPaths.Count == 0) return;

    // Confirmation dialog MUST run on UI thread — ShowDialog is an STA call
    var dialog = new ConfirmDeleteDialog(selectedPaths.Count, FormatSize(GetSelectedSizeBytes()));
    bool? result = dialog.ShowDialog();
    if (result != true) return;

    await ExecuteDeleteBatchAsync(selectedPaths, sendToRecycleBin: false);
}
```

### Pattern 4: Selection Summary — Derived Properties on MainViewModel

**What:** Walk the `RootNodes` tree after each `IsChecked` change to aggregate count and total bytes.

**Implementation strategy:** React to `FolderNode.PropertyChanged` events bubbling up, or recalculate on demand. Recalculate-on-demand is simpler but only works if triggered correctly.

**Recommended approach:** Subscribe to `PropertyChanged` on each node as it is added to the tree. When `IsChecked` changes on any node, call a private `UpdateSelectionSummary()` method on the ViewModel that walks all nodes and recomputes `SelectedCount` and `SelectedSizeBytes`.

```csharp
// MainViewModel additions
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(HasSelection))]
[NotifyPropertyChangedFor(nameof(SelectionSummaryText))]
private int _selectedCount;

[ObservableProperty]
[NotifyPropertyChangedFor(nameof(SelectionSummaryText))]
private long _selectedSizeBytes;

public bool HasSelection => SelectedCount > 0;

public string SelectionSummaryText => SelectedCount == 0
    ? string.Empty
    : $"{SelectedCount:N0} folder{(SelectedCount == 1 ? "" : "s")} selected — {FormatSize(SelectedSizeBytes)}";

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

private static IEnumerable<FolderNode> GetAllNodes(IEnumerable<FolderNode> nodes)
{
    foreach (var node in nodes)
    {
        yield return node;
        foreach (var child in GetAllNodes(node.Children))
            yield return child;
    }
}
```

### Pattern 5: Context Menu on TreeView Items

**What:** WPF `ContextMenu` attached to the `HierarchicalDataTemplate`'s root element (or to `TreeViewItem` via `ItemContainerStyle`). Commands bind to the parent Window's DataContext using `PlacementTarget` trick.

**The DataContext problem:** `ContextMenu` is a popup, not in the visual tree. `{Binding CommandX}` looks for `CommandX` on the `FolderNode`, not on `MainViewModel`. Fix: use `Tag` on the tree or the `PlacementTarget.DataContext` binding path.

```xml
<!-- Source: established WPF ContextMenu MVVM pattern -->
<!-- Attach ContextMenu to the HierarchicalDataTemplate root Grid -->
<Grid Tag="{Binding DataContext, RelativeSource={RelativeSource AncestorType=Window}}">
    <Grid.ContextMenu>
        <ContextMenu DataContext="{Binding PlacementTarget.Tag, RelativeSource={RelativeSource Self}}">
            <MenuItem Header="Send to Recycle Bin"
                      Command="{Binding RecycleBinDeleteCommand}" />
            <MenuItem Header="Delete Permanently"
                      Command="{Binding PermanentDeleteCommand}" />
        </ContextMenu>
    </Grid.ContextMenu>
    <!-- ... existing columns ... -->
</Grid>
```

### Anti-Patterns to Avoid

- **Propagating null (indeterminate) downward to children:** Only propagate `true` or `false` downward. Null is a computed state for parent nodes only. If you propagate null to children, checkboxes get stuck in indeterminate.
- **Calling `GetDefaultView().SortDescriptions` inside the IsChecked setter:** Sort is already applied; don't re-sort on every checkbox click. Keep IsChecked logic separate from sort logic.
- **Using `Directory.Delete(path, recursive: true)` for Recycle Bin:** `Directory.Delete` always permanently deletes. Always use `FileSystem.DeleteDirectory()` with the `RecycleOption` parameter.
- **Showing the Shell progress UI (`UIOption.AllDialogs`):** The locked decision requires a custom WPF progress bar. Use `UIOption.OnlyErrorDialogs` to suppress Windows' own dialog but still get error popups for edge cases; or use `UIOption.OnlyErrorDialogs` consistently and catch all exceptions.
- **Creating `Progress<T>` inside `Task.Run`:** Must be constructed on the UI thread before `Task.Run` — same rule as Phase 1/2. Violating this loses WPF SynchronizationContext marshaling.
- **Mutating the tree (removing nodes) during deletion:** Locked decision: no live mutations. Only update the tree after the full batch completes (via Rescan prompt).

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Recycle Bin deletion | Custom P/Invoke SHFileOperation wrapper | `Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory()` | exFAT edge cases, null-terminated path marshaling, FOF_ flag combinations — the VB wrapper handles all this correctly |
| Shell32 COM interop | Custom IFileOperation COM declarations | Same VB wrapper | IFileOperation COM requires 100+ lines of interop declarations for a task the VB wrapper solves in 1 line |
| Permanent delete | Custom recursive `Directory.Delete` with error-per-file | Same VB wrapper with `RecycleOption.DeletePermanently` | VB wrapper handles locked files, access denied, path too long with typed exceptions — custom code misses edge cases |
| Tri-state checkbox rendering | Custom checkbox control or custom XAML toggle | WPF `CheckBox` with `IsThreeState="True"` | WPF renders true/false/null natively; the indeterminate square is built-in |
| Dialog service abstraction | `IDialogService` interface + DI registration | Thin code-behind with `new ConfirmDeleteDialog().ShowDialog()` | One dialog doesn't justify a framework; code-behind is the right tradeoff here |

**Key insight:** The deletion domain has many edge cases that the OS Shell API handles correctly. The `Microsoft.VisualBasic.FileIO` wrapper is a first-party .NET abstraction over `SHFileOperation`/`IFileOperation` that handles Recycle Bin support, recursive deletion, and locked-file detection with proper typed exceptions. Building a custom wrapper introduces subtle bugs (null-terminated path buffers, flags, exFAT behavior) for zero benefit.

---

## Common Pitfalls

### Pitfall 1: Recycle Bin Fails Silently on exFAT / Network Drives

**What goes wrong:** `FileSystem.DeleteDirectory(..., RecycleOption.SendToRecycleBin)` on an exFAT drive or network share may throw an `IOException` or silently permanently delete (on older Windows versions) because those filesystems do not have a Recycle Bin.

**Why it happens:** The Recycle Bin is an NTFS-specific shell feature. exFAT, FAT32, network shares, and removable drives do not have a $RECYCLE.BIN directory.

**How to avoid:** Catch the exception in the per-folder retry wrapper. Report the error as "Recycle Bin not available on this drive — folder was not deleted." Do NOT fall back to permanent deletion silently — that violates the user's intent.

**Warning signs:** `IOException` with message containing "Recycle Bin" or operation returning without the folder being removed.

### Pitfall 2: Tri-State Propagation Infinite Loop

**What goes wrong:** Checking a parent node updates children, children update parent, parent updates children... stack overflow or infinite loop.

**Why it happens:** The `IsChecked` setter calls `UpdateCheckStateFromChildren()` which sets `_isChecked` and raises `PropertyChanged`, which the UI re-triggers the setter.

**How to avoid:** The `_isUpdating` boolean reentrancy guard is mandatory. Set it at the top of the setter, clear in a `finally` block. `UpdateCheckStateFromChildren()` must also check `_isUpdating` before proceeding.

**Warning signs:** UI freezes on checkbox click; StackOverflowException in the setter.

### Pitfall 3: ContextMenu DataContext Is Not MainViewModel

**What goes wrong:** ContextMenu `MenuItem.Command="{Binding RecycleBinDeleteCommand}"` fails because the `DataContext` of a `ContextMenu` popup is the `FolderNode`, not the `MainViewModel`.

**Why it happens:** `ContextMenu` is a floating popup — it is not in the WPF visual tree, so `RelativeSource AncestorType=Window` does not work from inside it.

**How to avoid:** Use the `Tag` + `PlacementTarget` pattern (shown in Code Examples above). Set `Tag="{Binding DataContext, RelativeSource={RelativeSource AncestorType=Window}}"` on the parent element, then bind inside the menu with `{Binding PlacementTarget.Tag, RelativeSource={RelativeSource Self}}`.

**Warning signs:** Context menu items do nothing when clicked; no binding errors in Output window (commands resolve to FolderNode properties that don't exist, so CanExecute returns false silently).

### Pitfall 4: Delete Commands Available While Scan Is Running

**What goes wrong:** User clicks "Delete" while a scan is still in progress — tree is partially populated, sizes may be wrong.

**Why it happens:** `IsTreeInteractive` currently gates only tree interaction (expand/collapse), not delete command availability.

**How to avoid:** `CanExecute` for delete commands must check `!IsScanning`. Since `[RelayCommand]` generates `CanExecute` from a `CanXxx()` method, add `private bool CanDeleteBatch() => !IsScanning && HasSelection;` to drive the delete command's enabled state.

**Warning signs:** Delete runs on a partial tree, misses nodes; or size totals in the summary are wrong.

### Pitfall 5: PathTooLongException on >260-char Paths

**What goes wrong:** `FileSystem.DeleteDirectory()` throws `PathTooLongException` on paths exceeding 260 characters, even though the app's manifest enables long paths.

**Why it happens:** The manifest's `<longPathAware>true</longPathAware>` enables long paths for .NET file I/O (`Directory.Delete`, `File.Delete`). However, `FileSystem.DeleteDirectory()` ultimately calls `SHFileOperation` which uses the legacy Win32 path limit and does NOT respect the long-path manifest.

**How to avoid:** For paths > 260 chars, catch `PathTooLongException` in the retry wrapper and report it in the error results. Optionally, fall back to `Directory.Delete(path, recursive: true)` for that specific path — it respects the long-path manifest. Document this as known behavior.

**Warning signs:** `PathTooLongException` in error results for folders with deeply nested paths (common in `node_modules`, `.git` repositories).

### Pitfall 6: Deleting a Parent When Children Are Also Selected

**What goes wrong:** User selects both `C:\Projects\App` and `C:\Projects\App\src`. The batch deletes `C:\Projects\App` first. Then tries to delete `C:\Projects\App\src` — it's already gone, throws `DirectoryNotFoundException`.

**Why it happens:** Recursive folder deletion removes all descendants. If any descendant is also in the selection list, its deletion will fail with `DirectoryNotFoundException`.

**How to avoid:** Before executing the batch, deduplicate the selected paths by removing any path that is a descendant of another selected path. Walk the list: if `pathA.StartsWith(pathB + "\")`, remove `pathA`.

**Warning signs:** `DirectoryNotFoundException` errors in results for folders that were inside other selected folders.

### Pitfall 7: Recycle Bin Silently Rejects Large Folders

**What goes wrong:** Large folders (> Recycle Bin quota) are silently permanently deleted by Windows instead of going to the Recycle Bin. No exception is thrown.

**Why it happens:** Windows default Recycle Bin has a size limit per drive. When a folder exceeds it, Windows bypasses the Recycle Bin. `SHFileOperation` with `FOF_ALLOWUNDO` (which `SendToRecycleBin` uses) does not throw in this case — it just deletes permanently.

**How to avoid:** This is a Windows limitation that cannot be detected reliably from application code. Document it in the help tooltip for "Send to Recycle Bin." Do not try to detect or prevent this behavior. (The user is informed via the OS notification "This item is too large to recycle.")

**Warning signs:** Large folders disappear without appearing in Recycle Bin; no error in results.

---

## Code Examples

Verified patterns from official documentation:

### Recycle Bin Delete (Microsoft.VisualBasic.FileIO)

```csharp
// Source: https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualbasic.fileio.filesystem.deletedirectory?view=net-9.0
using Microsoft.VisualBasic.FileIO;

// Send to Recycle Bin (no confirmation dialog)
FileSystem.DeleteDirectory(
    path,
    UIOption.OnlyErrorDialogs,
    RecycleOption.SendToRecycleBin);

// Permanent delete (no confirmation dialog — dialog handled by ViewModel before calling this)
FileSystem.DeleteDirectory(
    path,
    UIOption.OnlyErrorDialogs,
    RecycleOption.DeletePermanently);
```

### Permanent Delete Fallback for Long Paths

```csharp
// Source: .NET 9 Directory.Delete documentation
// Use when FileSystem.DeleteDirectory throws PathTooLongException
// Directory.Delete respects the longPathAware manifest entry
Directory.Delete(path, recursive: true);
```

### Tri-State CheckBox XAML in HierarchicalDataTemplate

```xml
<!-- Source: WPF CheckBox IsThreeState documentation pattern -->
<!-- Insert BEFORE the Name TextBlock inside the Name column Grid -->
<CheckBox Grid.Column="0"
          IsChecked="{Binding IsChecked, Mode=TwoWay}"
          IsThreeState="True"
          IsEnabled="{Binding IsSelectable}"
          VerticalAlignment="Center"
          Margin="2,0,4,0" />
```

### DeleteResult Record

```csharp
// Source: standard .NET record pattern
// Models/DeleteResult.cs
public sealed record DeleteResult(
    string Path,
    bool Success,
    string? ErrorMessage);
```

### DeleteProgressReport Record

```csharp
// Source: same pattern as ScanProgressReport (Phase 1)
// Models/DeleteProgressReport.cs
public sealed record DeleteProgressReport(
    int Completed,
    int Total,
    string CurrentPath);
```

### MainViewModel Delete Command Skeleton

```csharp
// Source: CommunityToolkit.Mvvm 8.3.2 [RelayCommand] pattern (same as Phase 1/2)
// MainViewModel.cs additions

private CancellationTokenSource? _deleteCts;

private bool CanSendToRecycleBin() => !IsScanning && !IsDeleting && HasSelection;
private bool CanDeletePermanently() => !IsScanning && !IsDeleting && HasSelection;

[RelayCommand(CanExecute = nameof(CanSendToRecycleBin))]
private async Task SendToRecycleBinAsync()
{
    var paths = GetSelectedDeletablePaths();
    if (paths.Count == 0) return;
    await ExecuteDeleteBatchAsync(paths, sendToRecycleBin: true);
}

[RelayCommand(CanExecute = nameof(CanDeletePermanently))]
private async Task DeletePermanentlyAsync()
{
    var paths = GetSelectedDeletablePaths();
    if (paths.Count == 0) return;

    // Confirmation dialog MUST run on UI thread before Task.Run
    var dialog = new ConfirmDeleteDialog(paths.Count, FormatSize(GetSelectedSizeBytes()));
    if (dialog.ShowDialog() != true) return;

    await ExecuteDeleteBatchAsync(paths, sendToRecycleBin: false);
}
```

### Deduplication Before Delete

```csharp
// Remove descendant paths to avoid deleting already-gone directories
private static List<string> DeduplicatePaths(IEnumerable<string> paths)
{
    var sorted = paths.OrderBy(p => p.Length).ToList();
    var result = new List<string>();
    foreach (var path in sorted)
    {
        bool isDescendant = result.Any(ancestor =>
            path.StartsWith(ancestor + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase));
        if (!isDescendant)
            result.Add(path);
    }
    return result;
}
```

---

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| SHFileOperation P/Invoke | Microsoft.VisualBasic.FileIO wrapper | .NET Core 3.0+ (VB runtime ported) | No P/Invoke boilerplate; typed exceptions; same underlying Shell API |
| IFileOperation COM interop | Same VB wrapper | Windows Vista (IFileOperation introduced) | COM approach is more powerful but VB wrapper is sufficient for single-folder deletion |
| Separate "Confirm" dialog via Prism interaction requests | `new Window().ShowDialog()` in command handler | WPF since day one | Simple apps don't need a dialog service for one confirmation |

**Deprecated/outdated:**
- `SHFileOperation` direct P/Invoke: Microsoft docs say "replaced in Windows Vista by IFileOperation" — but the VB wrapper is the right abstraction for .NET apps, not raw IFileOperation
- Custom tri-state checkbox UserControl: WPF's built-in `IsThreeState="True"` + `bool?` covers all needs without a custom control

---

## Open Questions

1. **Recycle Bin unavailability on exFAT — should the app warn proactively?**
   - What we know: `FileSystem.DeleteDirectory(..., SendToRecycleBin)` will throw `IOException` on exFAT drives; detection requires checking the filesystem type of the drive before deletion.
   - What's unclear: Whether the thrown exception message is consistent enough to detect "exFAT Recycle Bin unavailable" vs other IOException causes.
   - Recommendation: Do NOT pre-check filesystem type (adds complexity). Catch the IOException in the retry wrapper, report it in the error list as "Recycle Bin not supported. Folder was not deleted." Permanent delete succeeds on exFAT normally.

2. **Parent node IsChecked when parent has a mix of unloaded (unscanned) children**
   - What we know: Phase 2 supports lazy scanning — some nodes have `HasUnscannedChildren = true`. If a parent is checked but some children are not yet in the `Children` collection, the check propagation misses them.
   - What's unclear: Whether checking a parent with unloaded children should: (a) only select loaded children, (b) block selection until loaded, or (c) track "check all when loaded" intent.
   - Recommendation: Select only currently loaded children. If `HasUnscannedChildren` is true, parent becomes indeterminate (cannot be fully checked). Show tooltip: "Not all subfolders are loaded — partial selection only." This is the safest default.

3. **ContextMenu "Delete" acting on selected nodes vs right-clicked node**
   - What we know: User right-clicks a node that may or may not be checked. Locked decision says context menu has the same delete actions as the toolbar.
   - What's unclear: Does "Delete Permanently" via context menu act on all checked nodes, or only the right-clicked node?
   - Recommendation: Context menu acts on the full current selection (same as toolbar). This is the standard file-manager behavior (e.g., Windows Explorer). If the right-clicked node is not selected, clicking delete applies to only that node (auto-selects it first, then deletes).

---

## Sources

### Primary (HIGH confidence)
- [Microsoft Docs: FileSystem.DeleteDirectory — .NET 9](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualbasic.fileio.filesystem.deletedirectory?view=net-9.0) — API signature, RecycleOption enum, exceptions, .NET 9 availability
- [Microsoft Docs: RecycleOption Enum — .NET 9](https://learn.microsoft.com/en-us/dotnet/api/microsoft.visualbasic.fileio.recycleoption?view=net-9.0) — `DeletePermanently` (2), `SendToRecycleBin` (3) values confirmed
- [Microsoft Docs: SHFileOperation (shellapi.h)](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shfileoperationa) — Confirmed FOF_ALLOWUNDO = Recycle Bin; confirmed DE_PATHTOODEEP (0x79) error; confirmed "replaced in Vista by IFileOperation"
- [dotnet/runtime Issue #28296](https://github.com/dotnet/runtime/issues/28296) — Confirmed .NET team declined native RecycleBin API; recommended VB wrapper approach
- WPF CheckBox IsThreeState official pattern — `bool?` binding confirmed; null = indeterminate state confirmed

### Secondary (MEDIUM confidence)
- [Telerik Tri-State MVVM docs](https://docs.telerik.com/devtools/wpf/controls/radtreeview/how-to/howto-tri-state-mvvm) — Pattern for `DetermineCheckState()` + `UpdateCheckState()` + reentrancy guard; verified consistent with all WPF sources
- [WPF 2000 Things — IsThreeState](https://wpf.2000things.com/tag/isthreestate/) — Confirms `bool?` binding as the standard WPF tri-state pattern
- [Microsoft Q&A: ContextMenu command binding](https://learn.microsoft.com/en-us/answers/questions/1375822/how-to-bind-command-in-contextmenuitem) — PlacementTarget.Tag pattern for ContextMenu DataContext

### Tertiary (LOW confidence)
- Multiple WebSearch results on exFAT + Recycle Bin behavior — consistent claim that exFAT lacks Recycle Bin support, but no single authoritative Microsoft doc explicitly states this; treat as known-but-unverified

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — APIs are documented official .NET 9 APIs; CommunityToolkit.Mvvm already in project
- Architecture: HIGH — patterns are directly derived from Phase 1/2 codebase conventions + WPF official docs
- Pitfalls: MEDIUM-HIGH — most pitfalls are directly derivable from API documentation; exFAT/PathTooLong edge cases are LOW from search only
- Deletion API edge cases: MEDIUM — exFAT behavior unverified by official doc; PathTooLong limitation is documented in SHFileOperation spec

**Research date:** 2026-02-26
**Valid until:** 2026-09-26 (stable APIs; WPF CheckBox behavior and Shell APIs do not change frequently)
