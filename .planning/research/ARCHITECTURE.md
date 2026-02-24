# Architecture Patterns

**Domain:** Windows desktop folder cleanup tool
**Project:** FolderClean
**Researched:** 2026-02-24
**Confidence:** HIGH — based on well-established WPF MVVM patterns and Windows Shell API documentation

---

## Recommended Architecture

### Overview

FolderClean follows a layered architecture with strict separation between the UI (presentation layer), business logic (view models / application services), and platform services (file system, Shell API). This is the standard approach for WPF applications on Windows.

```
┌─────────────────────────────────────────────────────────┐
│                     UI Layer (XAML/WPF)                 │
│   TreeView + Checkboxes │ Toolbar │ Summary Dialog      │
└────────────────────┬────────────────────────────────────┘
                     │ Data Binding (two-way)
┌────────────────────▼────────────────────────────────────┐
│               ViewModel Layer (MVVM)                    │
│  MainViewModel │ FolderNodeViewModel │ SummaryViewModel  │
└──────┬─────────────────────────┬──────────────────────--┘
       │                         │
┌──────▼──────────┐   ┌──────────▼──────────────────────┐
│  SizeScanner    │   │     FileSystemService           │
│  (background    │   │  (directory enumeration,        │
│   Task/async)   │   │   folder tree building)         │
└──────┬──────────┘   └──────────┬──────────────────────┘
       │                         │
┌──────▼─────────────────────────▼──────────────────────┐
│               DeletionService                          │
│  (permanent: Directory.Delete                         │
│   Recycle Bin: VB FileSystem / SHFileOperation)       │
└────────────────────────────────────────────────────────┘
                     │
          Windows File System / Shell API
```

---

## Component Boundaries

| Component | Responsibility | Communicates With |
|-----------|---------------|-------------------|
| **UI Layer** (XAML Views) | Renders tree view with checkboxes, toolbar buttons, summary dialog. No business logic. | ViewModels via data binding only |
| **MainViewModel** | Orchestrates overall app state: root path, tree population, delete mode selection, triggers deletion flow | FolderNodeViewModel, FileSystemService, DeletionService |
| **FolderNodeViewModel** | Represents a single folder node in the tree: name, path, size, file count, is-checked state, children (lazy-loaded) | MainViewModel (selection propagation), SizeScannerService |
| **FileSystemService** | Enumerates directories on disk, builds the folder tree structure, handles access-denied gracefully | OS (System.IO) — pure data, no UI |
| **SizeScannerService** | Asynchronously calculates folder sizes and file counts recursively. Runs on background thread and updates nodes via IProgress<T> | FolderNodeViewModel (pushes results), System.IO |
| **DeletionService** | Executes batch deletion. Branches on mode: permanent (Directory.Delete recursive) or Recycle Bin (Shell API). Returns per-folder result (success/error). | Windows Shell API, System.IO |
| **SummaryDialog** (View + VM) | Shows selected folders and total size before permanent delete. User confirms or cancels. | MainViewModel (receives selections, returns bool) |

---

## Data Flow

### 1. Application Startup

```
User launches app
  → MainViewModel initializes with system drives (C:\, D:\, etc.)
  → FileSystemService.GetRootDrives() → list of DriveInfo
  → Each drive becomes a FolderNodeViewModel (collapsed, placeholder child)
  → UI renders top-level drive nodes in TreeView
```

### 2. Tree Expansion (Lazy Load)

```
User expands a node in TreeView
  → TreeViewItem.Expanded event → FolderNodeViewModel.LoadChildren()
  → FileSystemService.GetDirectories(path) → IEnumerable<DirectoryInfo>
  → Each subdirectory → new FolderNodeViewModel (with placeholder child for expand arrow)
  → SizeScannerService.ScanAsync(node) dispatched (non-blocking, background Task)
     → On completion: FolderNodeViewModel.Size and FileCount updated
     → UI re-renders size column via INotifyPropertyChanged
```

### 3. Selection Propagation (Checkbox)

```
User checks a FolderNodeViewModel
  → IsChecked set to true on that node
  → Propagates DOWN: all loaded child nodes set to IsChecked = true
  → Propagates UP: parent checks if all siblings checked → sets parent to true/null/false (tri-state)
  → MainViewModel.SelectedFolders (computed) re-evaluates → count + total size updates in toolbar
```

### 4. Deletion Trigger — Permanent Delete

```
User clicks "Delete Permanently"
  → MainViewModel.DeleteCommand executes
  → SummaryDialog opens, populated with SelectedFolders list + total size
  → User confirms
  → DeletionService.DeletePermanentAsync(selectedPaths) called
     → For each path: Directory.Delete(path, recursive: true)
     → Catches UnauthorizedAccessException, IOException per path
     → Returns DeletionResult[] (success/failure per folder)
  → Deleted nodes removed from FolderNodeViewModel tree
  → Failed nodes flagged in UI (icon or tooltip with error message)
```

### 5. Deletion Trigger — Move to Recycle Bin

```
User clicks "Move to Recycle Bin"
  → MainViewModel.RecycleCommand executes (no summary dialog — recoverable)
  → DeletionService.RecycleAsync(selectedPaths) called
     → Uses Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
          path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin)
     → OR SHFileOperation via P/Invoke for batch efficiency
  → Same result handling as permanent delete above
```

---

## Component Build Order

Build in dependency order — each layer depends on the one below it:

```
1. Domain Models (FolderNode, DeletionResult, DeletionMode enum)
   No dependencies. Define data contracts first.

2. FileSystemService
   Depends on: System.IO only. Pure platform wrapper.
   Testable in isolation.

3. SizeScannerService
   Depends on: FileSystemService (calls GetFiles/GetDirectories recursively).
   Background Task / IProgress<T> pattern.

4. DeletionService
   Depends on: Domain models (DeletionMode, DeletionResult).
   Windows Shell API + System.IO. Must handle partial failures gracefully.

5. FolderNodeViewModel
   Depends on: Domain models, FileSystemService (lazy load), SizeScannerService.

6. MainViewModel
   Depends on: FolderNodeViewModel, DeletionService, FileSystemService.
   Wires commands: Delete, Recycle, SelectAll, ClearAll, ChangeRoot.

7. UI / XAML Views
   Depends on: All ViewModels. Purely declarative — binds to VM properties.
   TreeView, checkboxes, toolbar, SummaryDialog.

8. App.xaml.cs / DI container
   Composes services, injects into ViewModels. Last to wire up.
```

---

## Key Windows APIs Involved

| API | Purpose | Notes |
|-----|---------|-------|
| `System.IO.Directory.GetDirectories()` | Enumerate child folders for tree building | Wrap in try/catch for UnauthorizedAccessException on protected dirs |
| `System.IO.DirectoryInfo` | Folder metadata (name, creation time, attributes) | Fast — no extra disk hit for name/path |
| `System.IO.Directory.Delete(path, recursive: true)` | Permanent deletion | Irreversible. Must confirm first. Fails if any file is locked. |
| `Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path, UIOption, RecycleOption.SendToRecycleBin)` | Move folder to Recycle Bin | Simplest Recycle Bin API. Available via `Microsoft.VisualBasic` reference. |
| `SHFileOperation` (Shell32.dll, P/Invoke) | Alternative Recycle Bin API, supports batch natively | More control but requires P/Invoke marshaling. Fallback if VB FileSystem is insufficient. |
| `DriveInfo.GetDrives()` | Enumerate mounted drives for root level | Filter to DriveType.Fixed and DriveType.Removable |
| `Task` / `IProgress<T>` | Background size scanning without blocking UI | IProgress<T>.Report() auto-marshals to UI thread — no manual Dispatcher call needed |
| `Dispatcher.InvokeAsync` | Marshal updates to UI thread when not using IProgress<T> | Required for ObservableCollection updates from background threads |

---

## Patterns to Follow

### Pattern 1: MVVM with INotifyPropertyChanged

**What:** Views bind to ViewModel properties. No code-behind business logic.
**When:** Always — this is the WPF standard.

```csharp
public class FolderNodeViewModel : INotifyPropertyChanged
{
    private long _sizeBytes;
    public long SizeBytes
    {
        get => _sizeBytes;
        set { _sizeBytes = value; OnPropertyChanged(); OnPropertyChanged(nameof(DisplaySize)); }
    }

    public string DisplaySize => FormatBytes(_sizeBytes);
    // UI auto-updates when SizeBytes is set from background thread result
}
```

### Pattern 2: Lazy-Loaded Tree with Placeholder Children

**What:** Folders start with a single dummy child node so the expand arrow appears. Real children load on first expand.
**When:** Any tree view over a file system — avoids scanning the entire drive on startup.

```csharp
public FolderNodeViewModel(string path, IFileSystemService fs)
{
    Path = path;
    Children = new ObservableCollection<FolderNodeViewModel>();
    Children.Add(_placeholder); // causes TreeViewItem to show expand arrow
}

public void LoadChildren()
{
    if (_childrenLoaded) return;
    Children.Clear();
    foreach (var dir in _fileSystemService.GetDirectories(Path))
        Children.Add(new FolderNodeViewModel(dir.FullName, _fileSystemService));
    _childrenLoaded = true;
}
```

### Pattern 3: Tri-State Checkbox Propagation

**What:** Checking a parent checks all visible children. If some but not all children are checked, parent shows indeterminate state (null for bool?).
**When:** Any tree view with multi-select checkboxes.

```csharp
public bool? IsChecked
{
    get => _isChecked;
    set
    {
        if (value == _isChecked) return;
        _isChecked = value;
        // Push down (only when explicitly true or false, not null/indeterminate)
        if (value.HasValue)
            foreach (var child in Children.Where(c => c != _placeholder))
                child.IsChecked = value;
        // Push up to parent
        Parent?.UpdateCheckStateFromChildren();
        OnPropertyChanged();
    }
}

private void UpdateCheckStateFromChildren()
{
    var states = Children.Select(c => c.IsChecked).Distinct().ToList();
    IsChecked = states.Count == 1 ? states[0] : null; // null = indeterminate
}
```

### Pattern 4: Async Size Scanning with IProgress<T>

**What:** Size scan runs on thread pool. Reports back to UI thread via IProgress.
**When:** Any background operation that needs to update UI incrementally.

```csharp
// In SizeScannerService:
public async Task ScanAsync(string path, IProgress<FolderSizeResult> progress)
{
    var result = await Task.Run(() => CalculateSizeRecursive(path));
    progress.Report(result); // marshals to UI thread automatically via synchronization context
}

// In FolderNodeViewModel wiring:
var progress = new Progress<FolderSizeResult>(r => { SizeBytes = r.Bytes; FileCount = r.Count; });
await _scanner.ScanAsync(Path, progress);
```

### Pattern 5: Per-Folder Result Object for Deletion

**What:** Deletion returns a result per folder rather than throwing globally.
**When:** Batch operations where partial success is valid and expected.

```csharp
public record DeletionResult(string Path, bool Success, string? ErrorMessage);

// Usage:
var results = await _deletionService.DeletePermanentAsync(selectedPaths);
var failures = results.Where(r => !r.Success).ToList();
// UI shows: "12 deleted, 1 failed: C:\Users\...\folder (Access Denied)"
```

---

## Anti-Patterns to Avoid

### Anti-Pattern 1: Scanning on UI Thread

**What:** Calling `Directory.GetFiles()` recursively on the main thread during tree expansion or size calculation.
**Why bad:** Freezes the UI for large folders (common on drives with thousands of files). App appears hung.
**Instead:** Use `Task.Run()` + `IProgress<T>` for all size scanning. Tree node expansion can be synchronous only for the immediate children (one level), not recursive.

### Anti-Pattern 2: Deleting While Iterating the Tree

**What:** Removing nodes from `ObservableCollection<FolderNodeViewModel>` inside a foreach loop over that same collection.
**Why bad:** `InvalidOperationException: Collection was modified` at runtime.
**Instead:** Collect all nodes to delete in a separate list first, then remove in a second pass after deletion confirms success.

### Anti-Pattern 3: Silently Swallowing Access Denied

**What:** Wrapping `Directory.GetDirectories()` in a catch-all that returns empty without marking the node.
**Why bad:** User sees folders that appear to have no children with no explanation. Looks like a bug.
**Instead:** Catch `UnauthorizedAccessException` specifically. Set `IsAccessDenied = true` on the node. Render with a lock icon or "(Access Denied)" suffix.

### Anti-Pattern 4: Aborting Batch Deletion on First Error

**What:** A single try/catch block for all selected folders that stops on first exception.
**Why bad:** If folder 2 of 10 fails due to a locked file, folders 3-10 never get processed.
**Instead:** Delete each folder in its own try/catch. Collect all results. Report failures after all attempts complete.

### Anti-Pattern 5: Hardcoded Root to C:\\

**What:** Hardcoding the tree root to C:\ only.
**Why bad:** Users with data on D:\, E:\, or USB drives cannot use the app for those locations.
**Instead:** Start with `DriveInfo.GetDrives()` filtered to Fixed and Removable types. Show all drives as root nodes. Also provide a folder picker (FolderBrowserDialog / OpenFolderDialog) to jump to any path directly.

### Anti-Pattern 6: No UI Virtualization

**What:** Rendering all tree nodes in the DOM simultaneously, even collapsed ones that aren't visible.
**Why bad:** With thousands of folders, memory usage spikes and scrolling stutters.
**Instead:** Confirm `VirtualizingPanel.IsVirtualizing="True"` and `VirtualizingPanel.VirtualizationMode="Recycling"` on the TreeView in XAML. These are not always on by default for TreeView.

---

## Scalability Considerations

| Concern | At 100 folders | At 10K folders | At 100K folders |
|---------|---------------|----------------|-----------------|
| Tree rendering | Instant | Smooth with UI virtualization enabled | Must confirm VirtualizingPanel.VirtualizationMode="Recycling" is set |
| Size scanning | Near-instant (<1 sec) | 5-30 sec on HDD, 1-5 sec SSD | Cancellation token needed; show progress bar per node |
| Deletion batch | <1 sec | 30-300 sec depending on file count | Progress reporting per folder; allow cancel mid-batch |
| Memory (nodes) | Negligible | ~5-50MB for ViewModels | Lazy-load children strictly — never pre-populate entire tree on startup |

---

## Suggested Directory Structure

```
FolderClean/
├── FolderClean.sln
└── FolderClean/
    ├── App.xaml                        ← Application entry, resources
    ├── App.xaml.cs                     ← DI wiring, startup, service registration
    ├── Models/
    │   ├── FolderNode.cs               ← Data record (path, size, count)
    │   ├── DeletionResult.cs           ← Result per folder (success/error)
    │   └── DeletionMode.cs             ← Enum: Permanent | RecycleBin
    ├── Services/
    │   ├── IFileSystemService.cs
    │   ├── FileSystemService.cs        ← Directory.GetDirectories wrapper
    │   ├── ISizeScannerService.cs
    │   ├── SizeScannerService.cs       ← Recursive size calc, async + IProgress<T>
    │   ├── IDeletionService.cs
    │   └── DeletionService.cs          ← Delete permanent + Recycle Bin logic
    ├── ViewModels/
    │   ├── MainViewModel.cs            ← App orchestration, commands, selected list
    │   ├── FolderNodeViewModel.cs      ← Tree node, checkbox tri-state, size display
    │   └── SummaryViewModel.cs         ← Confirmation dialog VM
    └── Views/
        ├── MainWindow.xaml             ← Shell: TreeView + toolbar
        ├── MainWindow.xaml.cs          ← Minimal code-behind (event → VM command only)
        └── SummaryDialog.xaml          ← Permanent delete confirmation dialog
```

---

## Sources

- Microsoft WPF TreeView documentation — TreeView, VirtualizingStackPanel, INotifyPropertyChanged — HIGH confidence (docs.microsoft.com/en-us/dotnet/desktop/wpf/controls/treeview)
- System.IO Namespace — Directory, DirectoryInfo, DriveInfo — HIGH confidence (docs.microsoft.com/en-us/dotnet/api/system.io)
- Microsoft.VisualBasic.FileIO.FileSystem — RecycleOption.SendToRecycleBin — HIGH confidence (docs.microsoft.com/en-us/dotnet/api/microsoft.visualbasic.fileio.filesystem.deletedirectory)
- Shell32 SHFileOperation — P/Invoke Recycle Bin alternative — HIGH confidence (docs.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shfileoperation)
- IProgress<T> and async WPF patterns — HIGH confidence (docs.microsoft.com/en-us/dotnet/standard/asynchronous-programming-patterns/task-based-asynchronous-pattern-tap)
- WPF MVVM pattern — well-established community standard, consistent across multiple authoritative Microsoft and community sources — HIGH confidence
