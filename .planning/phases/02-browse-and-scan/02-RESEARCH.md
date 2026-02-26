# Phase 2: Browse & Scan - Research

**Researched:** 2026-02-25
**Domain:** WPF TreeView with columns, hybrid scan strategy, pause/resume threading, recursive size aggregation
**Confidence:** HIGH (all major claims verified against official docs or official APIs)

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**Scan strategy:**
- Hybrid two-pass: scan 2-3 levels deep first (fast initial load with real sizes), then continue scanning deeper levels in the background
- Background continuation fills in deeper nodes progressively as scan proceeds
- Auto-scan starts immediately when user picks a folder via the folder picker — no separate Scan button
- Tree is read-only (no interaction) while a scan is running or paused; interaction unlocks when scan completes or is cancelled
- Opening a new folder while a scan is in progress cancels the current scan and starts fresh

**Pause/Resume:**
- Status bar shows Pause and Cancel buttons while a scan is active
- Pause stops the background scan (freeing disk I/O for other apps) while preserving scanned data in the tree
- Resume picks up the scan from where it paused
- Cancel discards the scan; user can open a new folder or rescan

**Sorting:**
- Column headers drive sorting — clicking a column header sorts by that column; clicking again reverses direction
- Sort applies within each level independently (each folder's immediate children sorted relative to siblings, not globally)
- Default sort on load: Name ascending (alphabetical)
- When user expands a folder while a sort is active, that folder's children appear pre-sorted by the active sort

**Tree node layout:**
- Single-line per node in a column-based layout (TreeListView style)
- Columns: Name | Size | Files | Last Modified
- Size = total recursive size (folder + all nested content)
- Files = total recursive file count
- While a node's data is still being computed: display "Scanning..." in Size and Files columns
- No expand/collapse arrow on leaf folders (folders with zero subfolders)

**Icons and visual indicators:**
- Standard folder icon on all nodes
- Protected folders + access-denied folders: lock overlay icon, greyed-out text (same visual)
- No status bar count for access-denied folders

**Empty states:**
- Leaf folders: no expand arrow (non-expandable nodes)
- Root has no subfolders: tree area blank, no message
- No folder selected yet: existing Phase 1 empty state (centered prompt)

### Claude's Discretion
- Exact depth for initial fast-scan pass (2 or 3 levels)
- Lock icon asset choice (built-in WPF geometry or image resource)
- Column widths and minimum/default sizes
- Exact pause/resume button placement within the status bar
- How "Scanning..." transitions to the real value (animate or instant swap)

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within phase scope.
</user_constraints>

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| NAVG-01 | User can open a folder picker dialog to select a starting directory to scan | `Microsoft.Win32.OpenFolderDialog` — native WPF .NET 8/9+ API, no extra packages |
| NAVG-02 | User can browse folders in a collapsible tree view | WPF TreeView + HierarchicalDataTemplate, FolderNode.Children collection |
| SCAN-01 | Tree view displays folder size per node | Recursive size aggregation — bubble up from leaves after scan completes per subtree |
| SCAN-02 | Tree view displays file count per node | Same aggregation pass as size — RecursiveFileCount property on FolderNode |
| SCAN-03 | Tree view displays last modified date and time per folder | `Directory.GetLastWriteTime()` added to ScanService during enumeration |
| SORT-01 | User can sort folders by size (largest first / smallest first) | Per-node `CollectionViewSource.GetDefaultView(Children)` + `SortDescription("RecursiveSizeBytes", ...)` |
| SORT-02 | User can sort folders by last modified date | Same mechanism — `SortDescription("LastModified", ...)` |
| SORT-03 | User can sort folders by name (A-Z / Z-A) | Same mechanism — `SortDescription("DisplayName", ...)` — this is the default on load |
</phase_requirements>

---

## Summary

Phase 2 requires a TreeListView-style UI (tree with sortable columns) that WPF does not provide natively as a single control. The recommended approach for this project is a pure WPF solution: a native `TreeView` using `HierarchicalDataTemplate`, with a custom column-layout achieved by a shared `GridViewColumnHeader` panel above the tree and per-row `Grid` templates inside each `TreeViewItem`. This avoids adding any new NuGet dependencies (no Telerik, DevExpress, or unmaintained open-source packages). Column-header click sorting is handled by attaching to `GridViewColumnHeader.Click` on a `ListView` style header panel in MVVM using an attached property or code-behind helper, with each node's `Children` collection sorted independently via `CollectionViewSource.GetDefaultView`.

The scan architecture must be refactored. The existing `ScanService.Scan()` is a flat, fully-recursive single pass. Phase 2 requires a hybrid two-pass strategy: an initial depth-limited structural pass (3 levels, for fast UI population), followed by a background continuation pass for deeper levels. `ScanService` becomes two distinct methods. The existing `BuildFolderNodes` in `MainViewModel` must be replaced by a true hierarchical build that creates `FolderNode.Children` collections. Recursive size and file count are computed by ScanService during the depth-first walk and bubbled up from children to parents.

Pause/Resume requires a `ManualResetEventSlim` initialized as set (running state). The scan loop calls `_pauseGate.Wait(token)` at each iteration — this blocks without spinning when paused and throws `OperationCanceledException` on cancel, making it the only new synchronization primitive needed.

**Primary recommendation:** Native WPF `TreeView` + `HierarchicalDataTemplate` + custom column grid layout, no new NuGet packages, `ManualResetEventSlim` for pause/resume, per-node `CollectionViewSource` for per-level sorting.

---

## Standard Stack

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| WPF (Microsoft.NET.Sdk / UseWPF) | .NET 9 | TreeView, GridView, column headers | Already in project; native controls avoid dependency overhead |
| CommunityToolkit.Mvvm | 8.3.2 (pinned) | ObservableObject, ObservableProperty, RelayCommand | Already in project; must NOT upgrade to 8.4 (preview language required) |
| Microsoft.Win32.OpenFolderDialog | Built into PresentationFramework.dll (.NET 8+) | Native folder picker dialog | Zero-dependency, modern Vista-style shell dialog, available since .NET 8 |

### Supporting
| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| System.ComponentModel (built-in) | .NET 9 | `ICollectionView`, `SortDescription`, `ListSortDirection` | Per-node sort via `CollectionViewSource.GetDefaultView(Children)` |
| System.Threading (built-in) | .NET 9 | `ManualResetEventSlim`, `CancellationToken` | Pause/resume and cancel of scan loop |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| Native WPF TreeView + custom grid layout | Telerik RadTreeListView | Telerik is commercial/licensed; overkill for this scope |
| Native WPF TreeView + custom grid layout | DevExpress TreeListView | Same — commercial, large dependency |
| Native WPF TreeView + custom grid layout | hazzik/TreeListView (Apache-2, GitHub) | Last commit 2014, no NuGet package, unmaintained |
| `ManualResetEventSlim` | `SemaphoreSlim.WaitAsync()` | SemaphoreSlim async wait is cleaner for pure async code but the scan runs in `Task.Run` on a thread pool thread, where blocking `ManualResetEventSlim.Wait(token)` is the correct pattern |
| `Microsoft.Win32.OpenFolderDialog` | `System.Windows.Forms.FolderBrowserDialog` | Old Win32 UI, not Vista-style; requires adding WinForms reference |

**Installation:** No new packages required. All APIs are built into the existing .NET 9 / WPF / CommunityToolkit.Mvvm 8.3.2 stack.

---

## Architecture Patterns

### Recommended Project Structure
```
FolderClean/
├── Models/
│   └── FolderNode.cs          # Add: Children, RecursiveSizeBytes, RecursiveFileCount,
│                              #      LastModified, IsExpanded, IsLeaf
├── Services/
│   ├── ScanService.cs         # Refactor: Add ScanShallow() + ScanDeep() OR
│                              #           depth-aware Scan(rootPath, maxDepth, ...)
│   └── SafetyService.cs       # Unchanged
├── ViewModels/
│   └── MainViewModel.cs       # Add: RootNodes, SortColumn, SortDirection,
│                              #      IsPaused, BrowseFolderCommand (real impl),
│                              #      PauseScanCommand, ResumeScanCommand
├── Controls/
│   └── TreeListView.cs        # Optional: custom control for the column-tree hybrid
│                              # OR handled purely in XAML
└── MainWindow.xaml            # Replace the empty <Grid> with TreeView + column layout
```

### Pattern 1: WPF TreeListView Column Layout (No Third-Party Dependency)

**What:** A WPF `ListView`/`GridView`-style column header row is placed above the `TreeView`. Column widths are shared via `SharedSizeGroup` or fixed-width bindings. Each `TreeViewItem` uses a `Grid` data template with cells sized to match the column headers. The tree indentation for the Name column is handled by a `TreeViewItem` style that sets left padding per-depth using a converter.

**When to use:** Always — this is the approach for FolderClean given no commercial deps.

**Column header structure (XAML):**
```xml
<!-- Source: Microsoft WPF documentation on GridView column header click sorting -->
<Grid>
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto"/>  <!-- column headers -->
        <RowDefinition Height="*"/>     <!-- tree -->
    </Grid.RowDefinitions>

    <!-- Fixed header row matching tree columns -->
    <Grid Grid.Row="0" Background="#F0F0F0">
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="*" MinWidth="200"/>     <!-- Name -->
            <ColumnDefinition Width="100"/>                  <!-- Size -->
            <ColumnDefinition Width="80"/>                   <!-- Files -->
            <ColumnDefinition Width="160"/>                  <!-- Last Modified -->
        </Grid.ColumnDefinitions>
        <GridViewColumnHeader Grid.Column="0" Content="Name"
            Command="{Binding SortCommand}" CommandParameter="DisplayName"/>
        <GridViewColumnHeader Grid.Column="1" Content="Size"
            Command="{Binding SortCommand}" CommandParameter="RecursiveSizeBytes"/>
        <GridViewColumnHeader Grid.Column="2" Content="Files"
            Command="{Binding SortCommand}" CommandParameter="RecursiveFileCount"/>
        <GridViewColumnHeader Grid.Column="3" Content="Last Modified"
            Command="{Binding SortCommand}" CommandParameter="LastModified"/>
    </Grid>

    <!-- Tree with matching column widths -->
    <TreeView Grid.Row="1"
              ItemsSource="{Binding RootNodes}"
              VirtualizingStackPanel.IsVirtualizing="True"
              VirtualizingStackPanel.VirtualizationMode="Recycling">
        <TreeView.ItemTemplate>
            <HierarchicalDataTemplate ItemsSource="{Binding SortedChildren}">
                <Grid>
                    <Grid.ColumnDefinitions>
                        <!-- Match header widths exactly (bind to same shared resource) -->
                        <ColumnDefinition Width="*" MinWidth="200"/>
                        <ColumnDefinition Width="100"/>
                        <ColumnDefinition Width="80"/>
                        <ColumnDefinition Width="160"/>
                    </Grid.ColumnDefinitions>
                    <TextBlock Grid.Column="0" Text="{Binding DisplayName}"/>
                    <TextBlock Grid.Column="1" Text="{Binding SizeDisplay}"/>
                    <TextBlock Grid.Column="2" Text="{Binding FileCountDisplay}"/>
                    <TextBlock Grid.Column="3" Text="{Binding LastModifiedDisplay}"/>
                </Grid>
            </HierarchicalDataTemplate>
        </TreeView.ItemTemplate>
    </TreeView>
</Grid>
```

**Indentation:** WPF `TreeView` automatically indents `TreeViewItem` children via its default `ItemContainerStyle`. The depth indentation is built in — no custom converter needed for standard use.

**Leaf node (no expand arrow):** Set `HasItems = false` via `ItemContainerStyle` trigger or bind `IsExpanded` to false and `HasItems` binding on `FolderNode.IsLeaf`. WPF `TreeViewItem` hides the expander automatically when `HasItems = false`.

```xml
<!-- TreeViewItem automatically hides expander when HasItems == false -->
<TreeView.ItemContainerStyle>
    <Style TargetType="TreeViewItem">
        <Setter Property="IsExpanded" Value="{Binding IsExpanded, Mode=TwoWay}"/>
    </Style>
</TreeView.ItemContainerStyle>
```

When `FolderNode.Children` is an empty collection, `HasItems` auto-resolves to `false` and WPF suppresses the toggle button.

### Pattern 2: Per-Level Sorting via ICollectionView

**What:** Each `FolderNode.Children` is an `ObservableCollection<FolderNode>`. The ViewModel maintains the active sort column and direction. When the user clicks a column header, `MainViewModel.SortCommand` is invoked, which calls `ApplySortToAll(RootNodes)` — a recursive method that calls `CollectionViewSource.GetDefaultView(node.Children)` on every node and applies a `SortDescription`.

**When to use:** Always — this is the correct WPF-native per-level sort pattern. `SortDescription` on the root-level `ICollectionView` sorts only the root; applying it to each node's `Children` view sorts at every level.

```csharp
// Source: Microsoft WPF documentation + MSDN forums consensus pattern
private void ApplySortToAll(IEnumerable<FolderNode> nodes)
{
    foreach (var node in nodes)
    {
        var view = CollectionViewSource.GetDefaultView(node.Children);
        view.SortDescriptions.Clear();
        view.SortDescriptions.Add(new SortDescription(_sortProperty, _sortDirection));
        // Recurse only into loaded children (those already in the tree)
        if (node.Children.Count > 0)
            ApplySortToAll(node.Children);
    }
}
```

**When new nodes arrive (background scan continuation):** The sort is applied in the scan progress callback, immediately after adding new children to a parent's `Children` collection. The view for that collection already has the active `SortDescription` from the initial sort, so new items slot into sorted position automatically because `ObservableCollection` changes trigger the `ICollectionView` to re-sort.

**Default sort on load:** After the initial fast pass populates `RootNodes`, apply `SortDescription("DisplayName", Ascending)` to all nodes before the tree renders.

### Pattern 3: Pause/Resume with ManualResetEventSlim

**What:** A `ManualResetEventSlim` initialized as set (running state). The scan loop calls `_pauseGate.Wait(token)` at the start of each folder iteration. Pause calls `Reset()`, Resume calls `Set()`. Cancel is handled by the existing `CancellationToken` — `Wait(token)` throws `OperationCanceledException` when cancelled while paused.

**Why `ManualResetEventSlim` not `SemaphoreSlim`:** The scan runs on a thread pool thread inside `Task.Run`. `ManualResetEventSlim.Wait(CancellationToken)` is the correct synchronous blocking pattern for thread pool work. `SemaphoreSlim.WaitAsync()` is for UI-thread async awaiting. Using `ManualResetEventSlim` avoids the need to change `ScanService` from synchronous to async.

```csharp
// In MainViewModel or a new ScanCoordinator class:
private readonly ManualResetEventSlim _pauseGate = new ManualResetEventSlim(initialState: true);

// ScanService.Scan() calls this at each folder:
// _pauseGate.Wait(token);  // blocks if paused; throws if cancelled

[RelayCommand(CanExecute = nameof(IsScanning))]
private void PauseScan()
{
    _pauseGate.Reset(); // pauses the scan
    IsPaused = true;
}

[RelayCommand(CanExecute = nameof(IsPaused))]
private void ResumeScan()
{
    _pauseGate.Set(); // resumes
    IsPaused = false;
}
```

**ViewModel state for button visibility:**
- Pause button: `IsScanning && !IsPaused`
- Resume button: `IsScanning && IsPaused`
- Cancel button: `IsScanning` (unchanged from Phase 1)

**Interaction lock:** Bind `TreeView.IsEnabled` to `!IsScanning` — the tree becomes read-only while scanning or paused, and interactive when scan completes or is cancelled.

### Pattern 4: Hybrid Two-Pass Scan Strategy

**What:** The existing `ScanService.Scan()` does a fully recursive depth-first walk. Phase 2 requires:
1. **Pass 1 (fast):** Scan up to depth 3 only. Build the tree structure with sizes for the first 3 levels. Populate `RootNodes` immediately so the user sees the tree. Mark any nodes that have subfolders beyond depth 3 as "has more children" (a stub child).
2. **Pass 2 (background continuation):** Continue scanning deeper levels in the background, adding children to the tree progressively via `IProgress<T>`.

**Depth recommendation (Claude's Discretion):** Use **depth 3** for the initial pass. Depth 2 is too shallow for typical project trees (e.g., C:\Users\name\Documents — you'd want Documents\Projects\MyProject visible). Depth 3 gives meaningful initial structure without excessive scan time.

**ScanService refactor approach:**

```csharp
// New signature - depth-aware, builds FolderNode tree directly
public static FolderNode? ScanTree(
    string rootPath,
    int maxDepth,           // Pass 1: 3; Pass 2: int.MaxValue
    IProgress<ScanProgressReport>? progress,
    ManualResetEventSlim pauseGate,
    CancellationToken token)
```

**Alternative:** Keep existing `Scan()` flat and build the tree in `MainViewModel`. But this loses the ability to compute recursive sizes during the scan (sizes must bubble up from leaves). Building the tree inside `ScanService` is cleaner — the service can compute `RecursiveSizeBytes` as it recurses.

**Recursive size aggregation:**

```csharp
// ScanService recursive build — returns recursive totals to parent
private static (long totalBytes, int totalFiles) BuildNodeRecursive(
    string path, int currentDepth, int maxDepth,
    FolderNode parentNode, ...)
{
    long myFiles = EnumerateFileSizes(path);   // direct files
    int myFileCount = EnumerateFileCount(path); // direct file count
    long childrenBytes = 0;
    int childrenFiles = 0;

    if (currentDepth < maxDepth)
    {
        foreach (var subdir in GetSubdirs(path))
        {
            _pauseGate.Wait(token);
            var childNode = FolderNode.Create(subdir);
            parentNode.Children.Add(childNode);
            var (cb, cf) = BuildNodeRecursive(subdir, currentDepth + 1, maxDepth, childNode, ...);
            childNode.RecursiveSizeBytes = childNode.OwnSizeBytes + cb;
            childNode.RecursiveFileCount = childNode.OwnFileCount + cf;
            childrenBytes += childNode.RecursiveSizeBytes;
            childrenFiles += childNode.RecursiveFileCount;
        }
    }
    return (myFiles + childrenBytes, myFileCount + childrenFiles);
}
```

**UI thread safety for Children.Add:** `ObservableCollection.Add()` must be called on the UI thread when the collection is bound to a `TreeView`. Use `IProgress<T>` callbacks to marshal adds to the UI thread (same pattern as Phase 1 — `Progress<T>` constructed on UI thread captures WPF SynchronizationContext).

### Pattern 5: Folder Picker (OpenFolderDialog)

**What:** `Microsoft.Win32.OpenFolderDialog` — built into `PresentationFramework.dll` since .NET 8. Native Vista-style shell dialog. Zero additional packages.

```csharp
// Source: https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.openfolderdialog
[RelayCommand]
private async Task BrowseFolderAsync()
{
    // Cancel any running scan first
    StartScanCancelCommand.Execute(null);

    var dialog = new Microsoft.Win32.OpenFolderDialog
    {
        Title = "Select a folder to scan",
        Multiselect = false
    };

    bool? result = dialog.ShowDialog();
    if (result == true)
    {
        string selectedPath = dialog.FolderName;
        await StartScanAsync(selectedPath, CancellationToken.None);
    }
}
```

**Note:** `ShowDialog()` must be called from the UI thread. Since `BrowseFolderAsync` is invoked from a button command (UI thread), this is safe.

### Pattern 6: FolderNode Model Additions

**New properties required on FolderNode for Phase 2:**

```csharp
// Children collection — bound as ItemsSource in HierarchicalDataTemplate
[ObservableProperty]
private ObservableCollection<FolderNode> _children = new();

// Own (non-recursive) file count for this directory level
[ObservableProperty]
private int _ownFileCount;

// Recursive totals — set after subtree is fully scanned
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(SizeDisplay))]
[NotifyPropertyChangedFor(nameof(IsScanning))]
private long _recursiveSizeBytes;

[ObservableProperty]
[NotifyPropertyChangedFor(nameof(FileCountDisplay))]
private int _recursiveFileCount;

// Last modified from Directory.GetLastWriteTime
[ObservableProperty]
private DateTime _lastModified;

// Two-way bound to TreeViewItem.IsExpanded
[ObservableProperty]
private bool _isExpanded;

// True when this node has no subfolders — hides expand arrow
public bool IsLeaf => Children.Count == 0 && !_hasUnscannedChildren;

// True during scan — drives "Scanning..." placeholder text
[ObservableProperty]
[NotifyPropertyChangedFor(nameof(SizeDisplay))]
[NotifyPropertyChangedFor(nameof(FileCountDisplay))]
private bool _isBeingScanned;

// Display property used by XAML column bindings
public string SizeDisplay => IsBeingScanned ? "Scanning..." : FormatSize(RecursiveSizeBytes);
public string FileCountDisplay => IsBeingScanned ? "Scanning..." : RecursiveFileCount.ToString("N0");
public string LastModifiedDisplay => LastModified == default ? "" : LastModified.ToString("g");
```

**CRITICAL — CommunityToolkit.Mvvm 8.3.2 pattern:** Use `[ObservableProperty]` on `_`-prefixed backing fields. Do NOT use partial property syntax — that requires `LangVersion=preview` which is incompatible with the pinned 8.3.2 version.

**Children collection thread safety:** `ObservableCollection<FolderNode>` is NOT thread-safe. All `.Add()` calls must happen on the UI thread. Use `IProgress<T>` to marshal child adds from the background scan thread.

### Anti-Patterns to Avoid

- **Sorting the root `ObservableCollection<FolderNode>` only:** `CollectionViewSource.GetDefaultView(RootNodes)` only sorts the root level. Every node's `Children` collection needs its own sort applied separately.
- **Using `RecurseSubdirectories = true` in `EnumerationOptions`:** Breaks per-directory error handling. Keep the existing per-call approach from Phase 1.
- **Calling `Children.Add()` from the background thread:** Crashes with `InvalidOperationException` — the cross-thread collection change notification cannot reach WPF's dispatcher. Must marshal through `IProgress<T>`.
- **Building the tree in `BuildFolderNodes()` as a flat list:** The existing Phase 1 `BuildFolderNodes` produces a flat `IReadOnlyList<FolderNode>`. Phase 2 requires a hierarchical structure. The flat helper must be replaced.
- **Using `ManualResetEventSlim.Wait()` without passing the `CancellationToken`:** Calling `_pauseGate.Wait()` (no token) while paused will block forever even after Cancel is clicked. Always pass the token: `_pauseGate.Wait(token)`.
- **Calling `OpenFolderDialog.ShowDialog()` from a non-UI thread:** Dialog must run on the UI thread. `RelayCommand` invokes commands on the UI thread by default — safe.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Folder picker dialog | Custom dialog, WinForms FolderBrowserDialog | `Microsoft.Win32.OpenFolderDialog` | Native .NET 9 API, Vista shell, zero deps |
| Per-level sorting | Custom sort propagation tree walker invoked on every render | `CollectionViewSource.GetDefaultView(node.Children)` + `SortDescription` | WPF handles re-sort automatically on `ObservableCollection` changes |
| Pause/resume | Boolean flag polling loop, `Thread.Sleep()` spin | `ManualResetEventSlim.Wait(token)` | Zero-CPU block while paused; automatic cancel-while-paused via token |
| Recursive size | Separate post-scan aggregation pass | Return totals from recursive scan function as it builds the tree | Single pass avoids double traversal |
| Tree indentation | Custom margin/padding calculator | WPF `TreeView` built-in indentation | TreeViewItem style handles depth indentation natively |
| Leaf node detection | Post-scan leaf marking | Empty `Children` collection → `HasItems=false` → WPF auto-hides expander | WPF `TreeViewItem` hides the toggle button when `HasItems` is false |

**Key insight:** WPF's `ICollectionView` system is designed exactly for per-collection sorting — trying to sort by re-ordering `ObservableCollection` items in code is wrong because it breaks live update behavior and triggers unnecessary collection change notifications.

---

## Common Pitfalls

### Pitfall 1: Children.Add() from Background Thread
**What goes wrong:** `ObservableCollection<FolderNode>.Add()` raises `CollectionChanged` which WPF dispatches — if called from a background thread, WPF throws `InvalidOperationException: The calling thread cannot access this object because a different thread owns it`.
**Why it happens:** `ObservableCollection` is not thread-safe.
**How to avoid:** Use the `IProgress<T>` pattern already established in Phase 1. `Progress<T>` is constructed on the UI thread, so its callbacks run on the UI thread — safe to call `Children.Add()` inside a progress callback.
**Warning signs:** `InvalidOperationException` in `ObservableCollection.OnCollectionChanged` or `NotifyCollectionChangedEventHandler`.

### Pitfall 2: ManualResetEventSlim.Wait() Without CancellationToken
**What goes wrong:** The background scan is paused. User clicks Cancel. The cancellation token fires — but `ManualResetEventSlim.Wait()` (called without the token) doesn't see it. The scan hangs forever even though the token is cancelled.
**Why it happens:** `ManualResetEventSlim.Wait()` without a `CancellationToken` ignores cancellation entirely.
**How to avoid:** Always call `_pauseGate.Wait(token)` — the overload that accepts a `CancellationToken`. This throws `OperationCanceledException` when the token fires, whether the gate is set or not.
**Warning signs:** Cancel button has no effect while scan is paused; app hangs on exit.

### Pitfall 3: Sort Applied Only to RootNodes View
**What goes wrong:** `CollectionViewSource.GetDefaultView(RootNodes)` is called in `SortCommand`. Root folders appear sorted, but expanding any folder shows children in insertion order (unsorted).
**Why it happens:** `GetDefaultView()` creates/returns the view for exactly the collection passed to it. Each `Children` collection is a separate `ObservableCollection` and has its own independent view.
**How to avoid:** Recursively apply `SortDescription` to every `Children` collection view — both at initial load and when new children arrive from background scan.
**Warning signs:** Root level sorts correctly; child levels are in random/scan order.

### Pitfall 4: SizeDisplay Shows Stale Data
**What goes wrong:** `FolderNode.SizeDisplay` returns a formatted string, but it's a computed property derived from `RecursiveSizeBytes`. If `RecursiveSizeBytes` changes (as background scan fills in deeper levels) but `SizeDisplay` doesn't notify change, the UI shows stale sizes.
**Why it happens:** CommunityToolkit.Mvvm generates `OnPropertyChanged` for `[ObservableProperty]` backing fields, but computed properties need explicit `[NotifyPropertyChangedFor(nameof(SizeDisplay))]` on the field that drives them.
**How to avoid:** Decorate `_recursiveSizeBytes` with `[NotifyPropertyChangedFor(nameof(SizeDisplay))]` and `_isBeingScanned` similarly.
**Warning signs:** Size column shows 0 or "Scanning..." even after scan completes; updating `RecursiveSizeBytes` in debugger shows correct value but UI doesn't update.

### Pitfall 5: VirtualizingStackPanel Kills TreeView Scroll
**What goes wrong:** Enabling `VirtualizingStackPanel.IsVirtualizing="True"` on a TreeView can cause scroll position to jump or the TreeView to freeze/become erratic, especially with expanded branches.
**Why it happens:** WPF's `VirtualizingStackPanel` has a known bug with `TreeView` when `CanContentScroll` is `false` (default for `ScrollViewer` in `TreeView`) — it measures with infinite height, defeating virtualization. The GitHub dotnet/wpf issue #1962 documents this.
**How to avoid:** Set `ScrollViewer.CanContentScroll="True"` alongside virtualization. Test with a large directory (C:\Windows or C:\Program Files). If behavior is erratic, disable virtualization — the UI is still usable for typical folder depths.
**Warning signs:** TreeView freezes after expansion, or scroll position resets to top after expanding a node.

### Pitfall 6: OpenFolderDialog on Non-UI Thread
**What goes wrong:** If `BrowseFolderAsync` is called in a way that yields to a background thread before calling `ShowDialog()`, the dialog will crash.
**Why it happens:** Win32 dialogs require STA thread (UI thread).
**How to avoid:** Call `ShowDialog()` directly in the `RelayCommand` handler before any `await`. `RelayCommand` from CommunityToolkit.Mvvm invokes on the UI thread — do not `await` before calling `ShowDialog()`.

### Pitfall 7: "Scanning..." Never Clears
**What goes wrong:** A node shows "Scanning..." in its size/file column even after the scan completes.
**Why it happens:** `IsBeingScanned` was set to `true` when the scan started but was never set to `false` on completion (especially if the scan was cancelled or threw).
**How to avoid:** Set `IsBeingScanned = false` in a `finally` block or in the scan completion handler. The completion callback must fire even for cancelled scans — the existing Phase 1 pattern already guarantees `IsComplete = true` is reported unconditionally.

---

## Code Examples

Verified patterns from official sources:

### OpenFolderDialog (Native .NET 9)
```csharp
// Source: https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.openfolderdialog?view=windowsdesktop-9.0
var dialog = new Microsoft.Win32.OpenFolderDialog
{
    Title = "Select a folder to scan",
    Multiselect = false
};
bool? result = dialog.ShowDialog();
if (result == true)
{
    string path = dialog.FolderName; // full path of selected folder
}
```

### TreeView Virtualization (Official Docs Pattern)
```xml
<!-- Source: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/how-to-improve-the-performance-of-a-treeview -->
<TreeView
    ItemsSource="{Binding RootNodes}"
    VirtualizingStackPanel.IsVirtualizing="True"
    VirtualizingStackPanel.VirtualizationMode="Recycling"
    ScrollViewer.CanContentScroll="True">
    <TreeView.ItemContainerStyle>
        <Style TargetType="TreeViewItem">
            <Setter Property="IsExpanded" Value="{Binding IsExpanded, Mode=TwoWay}"/>
        </Style>
    </TreeView.ItemContainerStyle>
    <TreeView.ItemTemplate>
        <HierarchicalDataTemplate ItemsSource="{Binding Children}">
            <!-- row content here -->
        </HierarchicalDataTemplate>
    </TreeView.ItemTemplate>
</TreeView>
```

### GridView Column Header Sort (Official Docs Pattern)
```csharp
// Source: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/how-to-sort-a-gridview-column-when-a-header-is-clicked
private void Sort(string sortBy, ListSortDirection direction)
{
    ICollectionView dataView = CollectionViewSource.GetDefaultView(lv.ItemsSource);
    dataView.SortDescriptions.Clear();
    dataView.SortDescriptions.Add(new SortDescription(sortBy, direction));
    dataView.Refresh();
}
```

**For per-level tree sort** (adapt from consensus MSDN/community pattern):
```csharp
// Each node's Children is its own ObservableCollection — get its view independently
private void ApplySortDescendants(ObservableCollection<FolderNode> collection)
{
    var view = CollectionViewSource.GetDefaultView(collection);
    view.SortDescriptions.Clear();
    view.SortDescriptions.Add(new SortDescription(_activeSortProperty, _activeSortDirection));
    foreach (var node in collection)
        ApplySortDescendants(node.Children);
}
```

### ManualResetEventSlim Pause/Resume with CancellationToken
```csharp
// Source: https://learn.microsoft.com/en-us/dotnet/standard/threading/how-to-listen-for-cancellation-requests-that-have-wait-handles
// ManualResetEventSlim.Wait(CancellationToken) — blocks while paused, throws if cancelled
private readonly ManualResetEventSlim _pauseGate = new ManualResetEventSlim(initialState: true);

// Inside scan loop (called from Task.Run thread):
foreach (var subdir in subdirectories)
{
    // Blocks here while paused; throws OperationCanceledException if token fires while waiting
    _pauseGate.Wait(cancellationToken);
    // ... process subdir
}

// UI thread commands:
void PauseScan() { _pauseGate.Reset(); }   // pauses
void ResumeScan() { _pauseGate.Set(); }    // resumes
```

### HierarchicalDataTemplate with FolderNode Children
```xml
<!-- WPF built-in pattern — no third-party deps -->
<HierarchicalDataTemplate DataType="{x:Type models:FolderNode}"
                          ItemsSource="{Binding Children}">
    <Grid>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="*" MinWidth="200"/>
            <ColumnDefinition Width="110"/>
            <ColumnDefinition Width="80"/>
            <ColumnDefinition Width="160"/>
        </Grid.ColumnDefinitions>
        <TextBlock Grid.Column="0" Text="{Binding DisplayName}" TextTrimming="CharacterEllipsis"/>
        <TextBlock Grid.Column="1" Text="{Binding SizeDisplay}" HorizontalAlignment="Right" Margin="0,0,8,0"/>
        <TextBlock Grid.Column="2" Text="{Binding FileCountDisplay}" HorizontalAlignment="Right" Margin="0,0,8,0"/>
        <TextBlock Grid.Column="3" Text="{Binding LastModifiedDisplay}"/>
    </Grid>
</HierarchicalDataTemplate>
```

---

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| `System.Windows.Forms.FolderBrowserDialog` | `Microsoft.Win32.OpenFolderDialog` | .NET 8.0 (2023) | Native WPF folder picker, no WinForms reference needed |
| `Thread` + `ManualResetEvent` (kernel) | `ManualResetEventSlim` (user-mode) | .NET 4.0+ | Up to 50x faster for short waits; supports `CancellationToken` directly |
| Third-party TreeListView (DevExpress, Telerik) | Native WPF TreeView + GridView headers | Ongoing | Commercial license avoided; native WPF is sufficient for this use case |

**Deprecated/outdated:**
- `System.Windows.Forms.FolderBrowserDialog`: Still works but shows old Win32 UI. `Microsoft.Win32.OpenFolderDialog` is the .NET 9 replacement.
- `VistaFolderBrowserDialog` from Ookii.Dialogs: Was the community workaround before .NET 8. Now superseded by the native API.
- `BackgroundWorker`: The original WPF background threading primitive. Replaced by `async`/`await` + `Task.Run` + `IProgress<T>` (the pattern already established in Phase 1).

---

## Open Questions

1. **Column width synchronization between header row and tree rows**
   - What we know: The header `Grid` and each `TreeViewItem` row `Grid` have independent column definitions. WPF does not automatically sync them.
   - What's unclear: The cleanest approach — SharedSizeGroup vs. fixed widths vs. binding to a shared resource.
   - Recommendation: Use fixed widths defined in `App.xaml` as resources (`<sys:Double x:Key="ColNameWidth">200</sys:Double>`), binding both header and row columns to the same key. Simpler than `SharedSizeGroup` (which has rendering quirks) and avoids duplicated magic numbers. Column resizing (drag to resize) can be a v2 feature.

2. **Lock icon asset for protected/denied nodes**
   - What we know: CONTEXT.md leaves this to Claude's discretion.
   - What's unclear: WPF built-in geometry vs. Unicode character vs. embedded image resource.
   - Recommendation: Use Unicode character `\uD83D\uDD12` (lock emoji) or the WPF Path geometry for a padlock. The lock Segoe MDL2 Assets glyph (`\uE72E`) is available on Windows 10/11 without any external font. No image file needed.

3. **Background scan continuation: how to add children to existing tree nodes**
   - What we know: Pass 2 must find the correct parent node in the existing tree and append children to its `Children` collection.
   - What's unclear: Whether to pass node references through `IProgress<T>` reports or use a path-keyed dictionary to look up parent nodes.
   - Recommendation: Build a `Dictionary<string, FolderNode>` (path → node) during Pass 1. Pass 2 looks up the parent by path, adds children, and updates recursive size/count up the ancestor chain.

---

## Sources

### Primary (HIGH confidence)
- [Microsoft.Win32.OpenFolderDialog official API](https://learn.microsoft.com/en-us/dotnet/api/microsoft.win32.openfolderdialog?view=windowsdesktop-9.0) — confirmed available .NET 8/9, FolderName property, ShowDialog() usage
- [How to sort a GridView column when a header is clicked — Microsoft Docs](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/how-to-sort-a-gridview-column-when-a-header-is-clicked) — GridViewColumnHeader.Click, SortDescription, CollectionViewSource.GetDefaultView pattern
- [How to improve the performance of a TreeView — Microsoft Docs](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/how-to-improve-the-performance-of-a-treeview) — VirtualizingStackPanel.IsVirtualizing, VirtualizationMode.Recycling XAML pattern
- [ManualResetEventSlim with CancellationToken — Microsoft Docs](https://learn.microsoft.com/en-us/dotnet/standard/threading/how-to-listen-for-cancellation-requests-that-have-wait-handles) — Wait(CancellationToken) pattern

### Secondary (MEDIUM confidence)
- [WPF TreeView virtualization issues — dotnet/wpf GitHub Issue #1962](https://github.com/dotnet/wpf/issues/1962) — ScrollViewer.CanContentScroll=True required for virtualization to work correctly
- [WPF TreeView per-level sorting — MSDN community consensus](https://social.msdn.microsoft.com/Forums/vstudio/en-US/86e33103-eeca-4181-a542-9da85923c2f4/) — GetDefaultView on each Children collection pattern
- [Pause/resume async task patterns — iditect.com](https://iditect.com/faq/csharp/a-pattern-to-pauseresume-an-async-task-in-c.html) — ManualResetEventSlim vs SemaphoreSlim comparison
- [hazzik/TreeListView — GitHub](https://github.com/hazzik/TreeListView) — Apache-2.0 license confirmed; last commit 2014, no NuGet package, not recommended

### Tertiary (LOW confidence)
- WebSearch consensus: Commercial TreeListView controls (Telerik, DevExpress, Actipro) provide out-of-box TreeListView but are all licensed/paid — consistent across all search results, not individually verified against current pricing

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — all APIs confirmed against official .NET 9 documentation
- Architecture: HIGH — WPF TreeView + HierarchicalDataTemplate is the documented native pattern; ICollectionView sort is official WPF API
- Pitfalls: HIGH — ObservableCollection thread safety and ManualResetEventSlim token requirement are documented .NET behaviors; VirtualizingStackPanel TreeView bug is a known filed issue
- Pause/Resume: HIGH — ManualResetEventSlim.Wait(CancellationToken) is official .NET API

**Research date:** 2026-02-25
**Valid until:** 2026-08-25 (stable WPF/CommunityToolkit.Mvvm APIs — 6 months)
