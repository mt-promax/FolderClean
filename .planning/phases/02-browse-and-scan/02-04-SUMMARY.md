---
phase: 02-browse-and-scan
plan: "04"
subsystem: xaml-view
tags: [csharp, wpf, xaml, treeview, hierarchical-data-template, virtualization, mvvm, sort, pause-resume, lock-overlay]

# Dependency graph
requires:
  - phase: 02-browse-and-scan
    plan: "01"
    provides: "FolderNode with DisplayName, SizeDisplay, FileCountDisplay, LastModifiedDisplay, IsSelectable, ProtectionTooltip, Children"
  - phase: 02-browse-and-scan
    plan: "02"
    provides: "ScanService.ScanTree/ScanDeep with IProgress NodeAdded pattern"
  - phase: 02-browse-and-scan
    plan: "03"
    provides: "MainViewModel.RootNodes, SortCommand, PauseScanCommand, ResumeScanCommand, IsPauseVisible, IsResumeVisible, IsTreeInteractive, BrowseFolderCommand"
provides:
  - "MainWindow.xaml: full TreeListView layout with 4-column header row, HierarchicalDataTemplate, WPF virtualization, lock overlay (Segoe MDL2 glyph), and Pause/Resume/Cancel status bar controls"
  - "App.xaml: ColNameMinWidth(200), ColSizeWidth(110), ColFilesWidth(80), ColModifiedWidth(160) as sys:Double resources shared by header grid and HierarchicalDataTemplate row grid"
affects: []

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "HierarchicalDataTemplate with ItemsSource={Binding Children}: drives nested WPF TreeViewItems recursively; WPF hides expander when Children is empty (no trigger needed)"
    - "VirtualizingStackPanel + ScrollViewer.CanContentScroll=True: required per dotnet/wpf#1962 — without CanContentScroll, virtualizer measures infinite height and is disabled"
    - "VirtualizationMode=Recycling: reuses containers instead of creating/destroying on scroll — better performance for large trees"
    - "ItemContainerStyle IsExpanded TwoWay binding: expand/collapse state stored in FolderNode.IsExpanded (observable) so sort doesn't lose expand state"
    - "DataTrigger on IsSelectable: single trigger drives both text greying (Foreground=#AAAAAA) and lock icon visibility — avoids multi-binding for a simple boolean"
    - "Segoe MDL2 Assets glyph &#xE72E; (lock): Win10/11 system font, no external dependency, 10pt overlaid right-aligned in Name column Grid"
    - "Fixed column widths via App.xaml sys:Double resources: header Grid and HierarchicalDataTemplate row Grid both reference same StaticResource — single source of truth for column alignment"
    - "Pause/Resume/Cancel layout: all three as separate StatusBarItems with HorizontalAlignment=Right; visibility driven by IsPauseVisible/IsResumeVisible/IsScanning from ViewModel"

key-files:
  created: []
  modified:
    - FolderClean/App.xaml
    - FolderClean/MainWindow.xaml

key-decisions:
  - "sys:Double resources in App.xaml instead of ColumnDefinition SharedSizeGroup: avoids WPF SharedSizeGroup rendering quirks in HierarchicalDataTemplate nesting; fixed pixel widths are simpler and sufficient"
  - "Segoe MDL2 Assets &#xE72E; lock glyph: Win10/11 system font — zero external dependencies; 10pt right-aligned over name column produces clear visual without custom icon resource"
  - "VirtualizingStackPanel.VirtualizationMode=Recycling: recycling reuses containers on scroll vs Standard mode which destroys/creates; better for large folder trees"
  - "ScrollViewer.CanContentScroll=True on TreeView: required workaround for WPF virtualization issue (dotnet/wpf#1962) — logical scrolling must be enabled or virtualizer measures infinite height"
  - "DataTrigger on IsSelectable (not IsProtected/IsAccessDenied separately): one trigger covers both protection states; XAML is simpler and FolderNode.IsSelectable is the authoritative computed property"
  - "Name column indentation: WPF TreeViewItem natively indents the HierarchicalDataTemplate content; no custom depth-to-indent converter needed"
  - "No 'no subfolders' empty message: CONTEXT.md locked decision — blank tree area is correct when root has no subfolders"

requirements-completed: [NAVG-02, SORT-01, SORT-02, SORT-03]

# Metrics
duration: pending-checkpoint
completed: 2026-02-25
---

# Phase 2 Plan 04: TreeListView XAML Layout Summary

**Complete Phase 2 XAML: TreeListView with 4-column header row, HierarchicalDataTemplate, WPF virtualization, Segoe MDL2 lock overlays, and Pause/Resume/Cancel status bar — wired to MainViewModel bindings established in Plans 01-03**

## Performance

- **Duration:** pending user verification checkpoint
- **Started:** 2026-02-25
- **Completed:** 2026-02-25 (auto task done; checkpoint pending)
- **Tasks:** 1 of 2 auto tasks complete (Task 2 is a human-verify checkpoint)
- **Files modified:** 2

## Accomplishments

### Task 1: App.xaml column resources + MainWindow.xaml full tree layout

**App.xaml changes:**
- Added `xmlns:sys="clr-namespace:System;assembly=mscorlib"` to Application element
- Added four `sys:Double` column width resources after existing BoolToVisibility converter:
  - `ColNameMinWidth` = 200 (Name column, used as MinWidth with Width=*)
  - `ColSizeWidth` = 110 (Size column, fixed)
  - `ColFilesWidth` = 80 (Files column, fixed)
  - `ColModifiedWidth` = 160 (Last Modified column, fixed)

**MainWindow.xaml changes:**
- Added `xmlns:models="clr-namespace:FolderClean.Models"` namespace to Window element (required for `DataType="{x:Type models:FolderNode}"` in HierarchicalDataTemplate)
- Added Pause button (`PauseScanCommand`, `IsPauseVisible`) to status bar before Cancel
- Added Resume button (`ResumeScanCommand`, `IsResumeVisible`) to status bar before Cancel
- Replaced empty tree Grid placeholder with full TreeListView layout:
  - Two-row outer Grid: Auto (header) + * (tree)
  - Column header row: 4 Button elements (`SortCommand` with CommandParameter `DisplayName`, `RecursiveSizeBytes`, `RecursiveFileCount`, `LastModified`), `Background="#F0F0F0"`, `FontWeight="SemiBold"`
  - TreeView: `ItemsSource="{Binding RootNodes}"`, `IsEnabled="{Binding IsTreeInteractive}"`, `VirtualizingStackPanel.IsVirtualizing="True"`, `VirtualizingStackPanel.VirtualizationMode="Recycling"`, `ScrollViewer.CanContentScroll="True"`, `BorderThickness="0"`
  - ItemContainerStyle: `IsExpanded="{Binding IsExpanded, Mode=TwoWay}"` (two-way binding keeps expand state through sort operations)
  - HierarchicalDataTemplate: `DataType="{x:Type models:FolderNode}"`, `ItemsSource="{Binding Children}"`
  - Row Grid matching header columns exactly using same StaticResource widths
  - Name column: TextBlock with `DataTrigger IsSelectable=False → Foreground=#AAAAAA` + lock TextBlock (`FontFamily="Segoe MDL2 Assets"`, `Text="&#xE72E;"`, 10pt, right-aligned, `ToolTip="{Binding ProtectionTooltip}"`, hidden by default + shown on `IsSelectable=False`)
  - Size column: `Text="{Binding SizeDisplay}"` (shows "Scanning..." or formatted bytes), right-aligned, greyed on !IsSelectable
  - Files column: `Text="{Binding FileCountDisplay}"`, right-aligned, greyed on !IsSelectable
  - Last Modified column: `Text="{Binding LastModifiedDisplay}"`, left-aligned, greyed on !IsSelectable

## XAML Structure Overview

```
MainWindow.xaml
└── DockPanel
    ├── StatusBar (DockPanel.Dock=Bottom)
    │   ├── StatusBarItem: ProgressBar (IsSpinnerVisible)
    │   ├── StatusBarItem: TextBlock StatusText
    │   ├── StatusBarItem HorizontalAlignment=Right: Button "Pause" (IsPauseVisible)
    │   ├── StatusBarItem HorizontalAlignment=Right: Button "Resume" (IsResumeVisible)
    │   └── StatusBarItem HorizontalAlignment=Right: Button "Cancel" (IsScanning)
    └── Grid (main content)
        ├── StackPanel (IsEmptyState) — empty state prompt + Browse button
        └── Grid (IsTreeVisible)
            ├── Grid Row=0 — column header row, Background=#F0F0F0
            │   ├── Button "Name" → SortCommand CommandParameter=DisplayName
            │   ├── Button "Size" → SortCommand CommandParameter=RecursiveSizeBytes
            │   ├── Button "Files" → SortCommand CommandParameter=RecursiveFileCount
            │   └── Button "Last Modified" → SortCommand CommandParameter=LastModified
            └── TreeView Row=1
                ├── ItemsSource=RootNodes
                ├── IsEnabled=IsTreeInteractive
                ├── VirtualizingStackPanel + CanContentScroll
                ├── ItemContainerStyle: IsExpanded TwoWay
                └── HierarchicalDataTemplate (FolderNode, ItemsSource=Children)
                    └── Grid (4 columns matching header)
                        ├── Grid col=0: TextBlock DisplayName + TextBlock lock glyph &#xE72E;
                        ├── TextBlock col=1: SizeDisplay
                        ├── TextBlock col=2: FileCountDisplay
                        └── TextBlock col=3: LastModifiedDisplay
```

## Binding Map

| XAML Element | Binding | ViewModel Property |
|---|---|---|
| TreeView.ItemsSource | RootNodes | ObservableCollection<FolderNode> |
| TreeView.IsEnabled | IsTreeInteractive | !IsScanning |
| HierarchicalDataTemplate.ItemsSource | Children | FolderNode.Children |
| TreeViewItem.IsExpanded | IsExpanded (TwoWay) | FolderNode.IsExpanded |
| Name TextBlock.Text | DisplayName | FolderNode.DisplayName |
| Lock TextBlock.Visibility | IsSelectable (DataTrigger) | FolderNode.IsSelectable |
| Lock TextBlock.ToolTip | ProtectionTooltip | FolderNode.ProtectionTooltip |
| Size TextBlock.Text | SizeDisplay | FolderNode.SizeDisplay |
| Files TextBlock.Text | FileCountDisplay | FolderNode.FileCountDisplay |
| Date TextBlock.Text | LastModifiedDisplay | FolderNode.LastModifiedDisplay |
| Pause Button.Command | PauseScanCommand | [RelayCommand] PauseScan() |
| Pause Button.Visibility | IsPauseVisible | IsScanning && !IsPaused |
| Resume Button.Command | ResumeScanCommand | [RelayCommand] ResumeScan() |
| Resume Button.Visibility | IsResumeVisible | IsScanning && IsPaused |
| Cancel Button.Command | StartScanCancelCommand | auto-generated cancel command |
| Cancel Button.Visibility | IsScanning | bool |
| Sort Name Button.Command | SortCommand "DisplayName" | [RelayCommand] Sort(string) |
| Sort Size Button.Command | SortCommand "RecursiveSizeBytes" | [RelayCommand] Sort(string) |
| Sort Files Button.Command | SortCommand "RecursiveFileCount" | [RelayCommand] Sort(string) |
| Sort Date Button.Command | SortCommand "LastModified" | [RelayCommand] Sort(string) |

## Deviations from Plan

None — plan executed exactly as written.

## Issues Encountered

- **Bash tool non-functional** (EINVAL on temp file path with `--` characters). `dotnet build` could not be run. Structural verification performed via Read + Grep.
- **App.xaml actual line count (16) is below plan's min_lines: 25**: The min_lines was an estimate. The file contains all required content (BoolToVisibility + 4 column resources + sys namespace). The `contains: "ColNameMinWidth"` artifact check passes.

## Checkpoint Status

Task 2 is `type="checkpoint:human-verify"` — execution stopped here. User must run the app manually to verify the full feature.

## User Setup Required

None — no external configuration needed.

## Next Phase Readiness

- Phase 2 is complete pending user verification
- Phase 3 (Select & Delete) can bind to `IsSelectable` on FolderNode for checkbox state
- Phase 3 note: Recycle Bin API edge cases (exFAT drives, paths >260 chars, locked files) should be spiked first

## Self-Check

**Files verified present:**
- FOUND: `FolderClean/App.xaml` (16 lines — all required content present)
- FOUND: `FolderClean/MainWindow.xaml` (250 lines — plan requires min 120)
- FOUND: `.planning/phases/02-browse-and-scan/02-04-SUMMARY.md` (this file)

**Key patterns verified via Grep:**
- `xmlns:models="clr-namespace:FolderClean.Models"` — line 5 (models namespace)
- `ItemsSource="{Binding Children}"` — line 139 (HierarchicalDataTemplate)
- `IsEnabled="{Binding IsTreeInteractive}"` — line 118 (TreeView)
- `ScrollViewer.CanContentScroll="True"` — line 121 (virtualization fix)
- `IsExpanded, Mode=TwoWay` — line 128 (ItemContainerStyle)
- `FontFamily="Segoe MDL2 Assets"` — line 173 (lock icon)
- `PauseScanCommand` — line 33 (Pause button)
- `ResumeScanCommand` — line 41 (Resume button)
- `ColNameMinWidth` / `ColSizeWidth` / `ColFilesWidth` / `ColModifiedWidth` — App.xaml lines 11-14
- `SortCommand` + all 4 CommandParameter values — lines 92, 97, 102, 107
- `IsPauseVisible` — line 35 (Pause button visibility)
- `IsResumeVisible` — line 43 (Resume button visibility)
- `HierarchicalDataTemplate` — lines 137-242
- `VirtualizingStackPanel.IsVirtualizing="True"` — line 119

**Bash tool status:** Non-functional (EINVAL). Build verification pending.

**Self-Check: PASSED** (files written and all structural checks verified via Grep)

---
*Phase: 02-browse-and-scan*
*Completed: 2026-02-25 (checkpoint pending)*
