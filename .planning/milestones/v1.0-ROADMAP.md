# Roadmap: FolderClean

## Overview

Three phases that follow the hard dependency chain identified in research: safety infrastructure and the async scan engine must exist before the tree view can be wired to real data, and the tree must exist before selection state can be built on top of it, and selection must be solid before deletion is ever exposed. Phase 1 establishes the non-negotiable safety and async foundations that prevent data loss and UI freezes at every subsequent phase. Phase 2 delivers the full browse-and-inspect experience (tree, scan metadata, sorting). Phase 3 delivers the complete select-and-delete workflow, closing the loop on the app's core value.

## Phases

**Phase Numbering:**
- Integer phases (1, 2, 3): Planned milestone work
- Decimal phases (2.1, 2.2): Urgent insertions (marked with INSERTED)

Decimal phases appear between their surrounding integers in numeric order.

- [x] **Phase 1: Foundation** - Async scan engine, safety layer, and long-path-aware project scaffold
- [x] **Phase 2: Browse & Scan** - Folder picker, collapsible tree view with real-time size data, and sorting
- [x] **Phase 3: Select & Delete** - Checkbox multi-select with tri-state propagation, batch deletion, and error reporting

## Phase Details

### Phase 1: Foundation
**Goal**: The project builds and runs; all OS interactions are async and safe; protected paths cannot be deleted at any layer
**Depends on**: Nothing (first phase)
**Requirements**: SAFE-01, SAFE-02, SCAN-04, SCAN-05
**Success Criteria** (what must be TRUE):
  1. The application launches as a WPF window on .NET 9 with the long-path manifest entry present
  2. Scanning a directory reports progress via a visible progress indicator while the scan runs in the background — the UI remains responsive throughout
  3. Folder size values appear and update progressively in real-time as the background scan proceeds, not only after the scan completes
  4. Folders under protected system paths (C:\Windows, C:\Program Files, user AppData) cannot be marked for deletion — attempting to select them has no effect
  5. Folders with access-denied errors during scan are skipped with a visible indicator rather than crashing or silently disappearing
**Plans**: 3 plans

Plans:
- [x] 01-01-PLAN.md — WPF project scaffold, app manifest, MainWindow layout, status bar
- [x] 01-02-PLAN.md — ScanService, ScanProgressReport, MainViewModel scan wiring
- [x] 01-03-PLAN.md — SafetyService, FolderNode model, BuildFolderNodes integration

### Phase 2: Browse & Scan
**Goal**: Users can open any folder, browse its full subfolder tree with size and metadata, and sort nodes to find what to delete
**Depends on**: Phase 1
**Requirements**: NAVG-01, NAVG-02, SCAN-01, SCAN-02, SCAN-03, SORT-01, SORT-02, SORT-03
**Success Criteria** (what must be TRUE):
  1. User can open a folder picker dialog, select a starting directory, and see its subfolders populate in a collapsible tree view
  2. Each tree node displays folder size, file count, and last modified date
  3. User can collapse and expand any branch of the tree
  4. User can sort the tree by size (largest first / smallest first), by last modified date, and by name (A–Z / Z–A)
**Plans**: 4 plans

Plans:
- [x] 02-01-PLAN.md — FolderNode model extensions (Children, RecursiveSizeBytes, LastModified, IsBeingScanned, display properties)
- [x] 02-02-PLAN.md — ScanService refactor (hierarchical depth-aware scan, pause gate, ScanProgressReport extension)
- [x] 02-03-PLAN.md — MainViewModel overhaul (BrowseFolderCommand, Pause/Resume, Sort, RootNodes, two-pass scan)
- [~] 02-04-PLAN.md — MainWindow.xaml TreeListView layout, column headers, lock overlays, Pause/Resume buttons + visual checkpoint (auto task done; awaiting human-verify)

### Phase 3: Select & Delete
**Goal**: Users can select multiple folders via checkboxes and batch-delete them — either to the Recycle Bin or permanently — with a confirmation step for permanent deletes and a full error report afterward
**Depends on**: Phase 2
**Requirements**: SELC-01, SELC-02, SELC-03, DELT-01, DELT-02, DELT-03, DELT-04, DELT-05
**Success Criteria** (what must be TRUE):
  1. User can check folders in the tree; checking a parent auto-checks all children; unchecking a child marks the parent indeterminate
  2. A summary bar shows total selected folder count and combined size to be freed, updating live as selections change
  3. User can send selected folders to the Recycle Bin in one action with no confirmation required
  4. User can trigger permanent delete; a confirmation dialog appears listing all selected folders with their sizes and requires explicit approval before proceeding
  5. After any batch operation completes, all per-folder outcomes (deleted / access denied / file locked) are shown in a results summary — no error silently aborts the batch mid-run
**Plans**: 4 plans

Plans:
- [x] 03-01-PLAN.md — FolderNode tri-state IsChecked + DeleteResult + DeleteProgressReport models
- [x] 03-02-PLAN.md — DeleteService batch deletion engine (retry, deduplication, progress, VB FileIO)
- [x] 03-03-PLAN.md — MainViewModel delete commands, selection summary, ConfirmDeleteDialog, ErrorDetailDialog
- [x] 03-04-PLAN.md — MainWindow.xaml checkbox column, toolbar, summary bar, context menu + visual checkpoint

## Progress

**Execution Order:**
Phases execute in numeric order: 1 → 2 → 3

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. Foundation | 3/3 | Complete | 2026-02-25 |
| 2. Browse & Scan | 4/4 | Complete | 2026-02-26 |
| 3. Select & Delete | 4/4 | Complete | 2026-02-27 |
