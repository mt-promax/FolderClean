---
phase: 03-select-and-delete
plan: "04"
subsystem: ui
tags: [wpf, xaml, mvvm, checkbox, context-menu, delete-toolbar, shared-size-group, inverseconverter]

# Dependency graph
requires:
  - phase: 03-select-and-delete/03-03
    provides: MainViewModel delete commands, selection tracking, ConfirmDeleteDialog, ErrorDetailDialog
  - phase: 02-browse-and-scan/02-04
    provides: MainWindow.xaml Phase 2 tree layout (column headers, lock icons, virtualization)
provides:
  - Full Phase 3 select-and-delete UI surface in MainWindow.xaml
  - Checkbox column in tree with tri-state IsChecked TwoWay binding
  - Send to Recycle Bin and Delete Permanently toolbar buttons with InverseBoolToVisibility
  - Cancel delete toolbar button replacing delete buttons during deletion
  - Selection summary bar (HasSelection, SelectionSummaryText)
  - Delete progress bar in status bar
  - Composite status WrapPanel with StatusText + X-failed Hyperlink + Rescan + Skip buttons
  - Right-click context menu via PlacementTarget.Tag pattern
  - InverseBoolToVisibilityConverter in App.xaml.cs
  - RescanCommand on MainViewModel (re-scan last path without re-opening dialog)
  - Column alignment via custom TreeViewItem ControlTemplate + SharedSizeGroup="cbx"
  - FolderNode.IsLeaf change notifications triggered by Children.CollectionChanged and HasUnscannedChildren set
affects:
  - Phase 3 completion (this is the final plan of phase 3)

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "PlacementTarget.Tag pattern for ContextMenu binding to MainViewModel (ContextMenu is outside visual tree, cannot use RelativeSource AncestorType=Window)"
    - "InverseBoolToVisibilityConverter: true->Collapsed, false->Visible — pair with BoolToVisibility for button swap pattern during delete"
    - "Custom TreeViewItem ControlTemplate: removes native expand toggle at x=0, adds explicit toggle column + children indent via ItemsPresenter.Margin — required for pixel-perfect column alignment with header"
    - "SharedSizeGroup='cbx' on checkbox column — syncs checkbox width across all tree levels with the header spacer column"
    - "Grid.IsSharedSizeScope='True' on tree container Grid — required for SharedSizeGroup to propagate across HierarchicalDataTemplate and header rows"
    - "ScrollViewer.HorizontalScrollBarVisibility=Disabled on TreeView — bounds * Name column so TextTrimming works and fixed-width columns stay aligned"
    - "RescanCommand stores _currentPath on browse, re-scans without reopening dialog — needed because BrowseFolderCommand opens file picker which would annoy users wanting a quick rescan"

key-files:
  created: []
  modified:
    - FolderClean/MainWindow.xaml
    - FolderClean/App.xaml
    - FolderClean/App.xaml.cs
    - FolderClean/ViewModels/MainViewModel.cs
    - FolderClean/Models/FolderNode.cs

key-decisions:
  - "InverseBoolToVisibilityConverter placed in App.xaml.cs after App class — avoids a separate Converters.cs file while staying in the same FolderClean namespace"
  - "RescanCommand added to MainViewModel: stores _currentPath on browse, re-scans without reopening dialog — BrowseFolderCommand opens file picker which is wrong for the post-deletion Rescan prompt"
  - "Custom TreeViewItem ControlTemplate: removes WPF's native 19px expand-arrow indent, replaces with explicit ToggleButton column so checkbox column aligns with the 19px header spacer; children indented 19px via ItemsPresenter.Margin instead of native indenting"
  - "CheckBox moved to its own flat SharedSizeGroup='cbx' column in the custom ControlTemplate — SharedSizeGroup syncs width across all HierarchicalDataTemplate instances and header"
  - "ScrollViewer.HorizontalScrollBarVisibility=Disabled on TreeView required to constrain the * Name column; without it WPF measures items in infinite space, TextTrimming never fires, fixed columns shift right"
  - "FolderNode fires IsLeaf PropertyChanged on Children.CollectionChanged and HasUnscannedChildren set — without this, expand arrows appear/disappear only after full rebind"
  - "[NotifyCanExecuteChangedFor] added to _selectedCount for SendToRecycleBinCommand and DeletePermanentlyCommand — CanExecute was never re-evaluated so toolbar buttons stayed disabled after checkbox tick"

patterns-established:
  - "Button swap via BoolToVisibility / InverseBoolToVisibility: two sibling controls, one visible when IsDeleting=true, one when false — no code-behind required"
  - "ContextMenu binding via PlacementTarget.Tag: set Tag={Binding DataContext, RelativeSource={RelativeSource AncestorType=Window}} on root Grid; ContextMenu binds DataContext={Binding PlacementTarget.Tag, RelativeSource={RelativeSource Self}}"

requirements-completed: [SELC-01, SELC-02, SELC-03, DELT-01, DELT-02, DELT-03, DELT-04]

# Metrics
duration: ~55min
completed: 2026-02-27
---

# Phase 3 Plan 04: MainWindow.xaml Phase 3 UI Surface Summary

**Complete select-and-delete UI surface: checkbox tree, toolbar with Send/Delete/Cancel-delete button swap, selection summary bar, right-click context menu via PlacementTarget.Tag, and post-deletion Rescan/Skip/X-failed status bar — with pixel-perfect column alignment via custom TreeViewItem ControlTemplate and SharedSizeGroup**

## Performance

- **Duration:** ~55 min (includes 3 post-checkpoint bug fix commits)
- **Started:** 2026-02-27
- **Completed:** 2026-02-27
- **Tasks:** 2 (Task 1: auto — MainWindow rewrite; Task 2: checkpoint:human-verify — approved)
- **Files modified:** 5

## Accomplishments

- Rewrote MainWindow.xaml with the complete Phase 3 UI surface: tri-state checkboxes, delete toolbar with button swap during deletion, selection summary bar, delete progress bar, composite status WrapPanel with Rescan/Skip/X-failed, and right-click context menu
- Fixed three bugs discovered during human verification: toolbar buttons not enabling on selection (missing [NotifyCanExecuteChangedFor]), TreeView column misalignment (missing HorizontalScrollBarVisibility=Disabled), and checkbox column not aligning with header (required custom TreeViewItem ControlTemplate + SharedSizeGroup)
- Added RescanCommand to MainViewModel so the post-deletion Rescan button re-scans the last path without reopening the Browse dialog

## Task Commits

Each task was committed atomically:

1. **Task 1: Update MainWindow.xaml with checkbox column, toolbar, summary bar, context menu, delete progress, and interactive post-deletion prompt** - `6836ecd` (feat)
2. **Post-checkpoint fix: Enable toolbar delete buttons on selection and rescan same path** - `1ce9948` (fix)
3. **Post-checkpoint fix: Constrain TreeView width so columns stay aligned** - `425a694` (fix)
4. **Post-checkpoint fix: Align tree columns with header by removing native TreeViewItem toggle** - `18198c2` (fix)
5. **Task 2: Visual/functional verification** — human-verify checkpoint, approved by user

## Files Created/Modified

- `FolderClean/MainWindow.xaml` — Full Phase 3 UI rewrite: checkbox column (IsThreeState TwoWay), toolbar (Send to Recycle Bin, Delete Permanently, Cancel delete with InverseBoolToVisibility swap), selection summary bar, delete progress bar, composite status WrapPanel, right-click ContextMenu; custom TreeViewItem ControlTemplate for column alignment; SharedSizeGroup='cbx'; HorizontalScrollBarVisibility=Disabled
- `FolderClean/App.xaml` — Registered InverseBoolToVisibilityConverter resource (key: InverseBoolToVisibility)
- `FolderClean/App.xaml.cs` — Added InverseBoolToVisibilityConverter class (true->Collapsed, false->Visible)
- `FolderClean/ViewModels/MainViewModel.cs` — Added RescanCommand (_currentPath saved on browse, re-scans without dialog); added [NotifyCanExecuteChangedFor] on _selectedCount for SendToRecycleBinCommand and DeletePermanentlyCommand
- `FolderClean/Models/FolderNode.cs` — Fire IsLeaf PropertyChanged on Children.CollectionChanged and HasUnscannedChildren set so expand arrows update live during scan

## Decisions Made

- **RescanCommand vs BrowseFolderCommand for post-deletion Rescan button:** BrowseFolderCommand opens the file picker dialog which would interrupt the user. Added RescanCommand that re-scans _currentPath directly.
- **Custom TreeViewItem ControlTemplate:** WPF's default template inserts ~19px before ContentPresenter for the native expand toggle. This shifts all row content right of the header columns. Replacing the template with an explicit ToggleButton column + 19px ItemsPresenter.Margin gives pixel-precise control.
- **SharedSizeGroup="cbx" for checkbox column:** Syncs the checkbox column width across all tree levels and the column header row via Grid.IsSharedSizeScope on the container — no hardcoded pixel widths that would break at different DPI.
- **InverseBoolToVisibilityConverter in App.xaml.cs:** Placed after the App class definition. Keeps converter co-located with BoolToVisibilityConverter (also in App.xaml), zero extra files.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Toolbar delete buttons not enabling when a checkbox is ticked**
- **Found during:** Task 2 (human-verify checkpoint)
- **Issue:** CanExecute on SendToRecycleBinCommand and DeletePermanentlyCommand checks HasSelection (_selectedCount > 0), but [NotifyCanExecuteChangedFor] was not declared on _selectedCount, so MVVMTK never triggered CanExecute re-evaluation when _selectedCount changed. Buttons stayed disabled.
- **Fix:** Added [NotifyCanExecuteChangedFor(nameof(SendToRecycleBinCommand))] and [NotifyCanExecuteChangedFor(nameof(DeletePermanentlyCommand))] attributes to the _selectedCount field in MainViewModel.cs.
- **Files modified:** FolderClean/ViewModels/MainViewModel.cs
- **Verification:** Ticking a checkbox immediately enables both toolbar buttons.
- **Committed in:** 1ce9948

**2. [Rule 1 - Bug] Rescan button reopened Browse dialog instead of re-scanning same path**
- **Found during:** Task 2 (human-verify checkpoint)
- **Issue:** The status bar Rescan button was wired to BrowseFolderCommand, which opens the FolderBrowserDialog. Users clicking Rescan after a deletion should re-scan the current folder, not choose a new one.
- **Fix:** Added RescanCommand to MainViewModel: saves _currentPath on successful browse; RescanCommand checks _currentPath is non-null/non-empty and calls StartScanAsync(_currentPath) directly.
- **Files modified:** FolderClean/ViewModels/MainViewModel.cs, FolderClean/MainWindow.xaml (wired button to RescanCommand)
- **Verification:** After deletion, clicking Rescan re-scans the same folder without opening a dialog.
- **Committed in:** 1ce9948

**3. [Rule 1 - Bug] TreeView columns misaligned — fixed-width columns shifted right, TextTrimming not working**
- **Found during:** Task 2 (human-verify checkpoint)
- **Issue:** WPF measures TreeView items in infinite horizontal space by default. This prevented the * Name column from constraining itself, so long names never ellipsized and fixed-width Size/Files/Date/Type columns shifted off-screen.
- **Fix:** Added ScrollViewer.HorizontalScrollBarVisibility="Disabled" to the TreeView and TextTrimming="CharacterEllipsis" to Files, Last Modified, and Type TextBlocks.
- **Files modified:** FolderClean/MainWindow.xaml
- **Verification:** Long folder names ellipsize; fixed columns stay aligned with header.
- **Committed in:** 425a694

**4. [Rule 1 - Bug] Checkbox column misaligned with header spacer — shifted right due to native TreeViewItem expand arrow**
- **Found during:** Task 2 (human-verify checkpoint)
- **Issue:** WPF's default TreeViewItem ControlTemplate inserts ~19px before ContentPresenter for the native expand-arrow ToggleButton. This shifted all row content 19px right of the column header, with the offset increasing at deeper tree levels.
- **Fix:** Overrode TreeViewItem ControlTemplate to remove the native toggle; added an explicit 19px ToggleButton column in the item template; children indented via ItemsPresenter.Margin="19,0,0,0"; moved CheckBox to its own SharedSizeGroup="cbx" column; updated header columns to match (19px spacer + Auto(cbx) + Name* + fixed cols); added Grid.IsSharedSizeScope="True" to the tree area container. Also added IsLeaf PropertyChanged notifications to FolderNode on Children.CollectionChanged and HasUnscannedChildren set so expand arrows appear/disappear live during scan.
- **Files modified:** FolderClean/MainWindow.xaml, FolderClean/Models/FolderNode.cs
- **Verification:** Checkbox column visually aligns with header at all tree depths; expand arrows appear for non-leaf nodes and disappear when a node has no children after scan.
- **Committed in:** 18198c2

---

**Total deviations:** 4 auto-fixed (all Rule 1 - Bug)
**Impact on plan:** All four fixes were essential for the UI to function and be visually correct. The toolbar buttons, column alignment, and Rescan behavior are core interactions. No scope creep — all fixes were required to satisfy the plan's truths.

## Issues Encountered

- WPF's TreeViewItem default ControlTemplate imposes a non-obvious ~19px indent before ContentPresenter that is invisible in the template source. Discovered only at runtime during human verification. The custom ControlTemplate solution is the correct WPF pattern but requires care with IsExpanded, IsSelected, and the ToggleButton's IsChecked binding to ItemsSource count.
- The SharedSizeGroup approach for the checkbox column requires Grid.IsSharedSizeScope="True" on a common ancestor of all size-sharing grids. In HierarchicalDataTemplate, this ancestor must be placed carefully — it was set on the tree area container Grid so it spans both header row and tree items.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

Phase 3 is now **complete**. All four plans executed:
- 03-01: FolderNode tri-state IsChecked + DTOs
- 03-02: DeleteService batch deletion engine
- 03-03: MainViewModel delete commands, ConfirmDeleteDialog, ErrorDetailDialog
- 03-04: MainWindow.xaml full Phase 3 UI surface (this plan)

The application is functional end-to-end:
- Multi-folder selection with tri-state propagation
- Recycle Bin and permanent delete with confirmation
- Cancel delete during batch operation
- Post-deletion results: Rescan / Skip / X-failed hyperlink
- Error detail dialog for failed deletions

No blockers for future work. The Recycle Bin API edge case note (exFAT, long paths, locked files) was addressed in the DeleteService (03-02) — PathTooLongException fallback to Directory.Delete for permanent mode; locked files reported as errors. The app is at v1.0 feature completeness.

---
*Phase: 03-select-and-delete*
*Completed: 2026-02-27*

## Self-Check: PASSED

- FOUND: .planning/phases/03-select-and-delete/03-04-SUMMARY.md
- FOUND: commit 6836ecd (feat: Phase 3 UI rewrite)
- FOUND: commit 1ce9948 (fix: toolbar buttons + RescanCommand)
- FOUND: commit 425a694 (fix: TreeView column alignment)
- FOUND: commit 18198c2 (fix: TreeViewItem ControlTemplate + SharedSizeGroup)
- FOUND: FolderClean/MainWindow.xaml
- FOUND: FolderClean/App.xaml
- FOUND: FolderClean/App.xaml.cs
- FOUND: FolderClean/ViewModels/MainViewModel.cs
- FOUND: FolderClean/Models/FolderNode.cs
