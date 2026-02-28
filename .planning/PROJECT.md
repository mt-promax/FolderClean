# FolderClean

## What This Is

A Windows desktop application for cleaning up folder clutter. Users browse their file system via a collapsible tree view, inspect folder sizes and file counts, sort by size or date to find what to remove, then multi-select subfolders via checkboxes and batch delete them — either permanently or to the Recycle Bin — in a single action.

## Core Value

Select multiple folders at once and delete them in one action — eliminating the tedium of removing them one by one through File Explorer.

## Current Milestone: v1.1 Polish & UX

**Goal:** Improve day-to-day usability with keyboard navigation, adaptive theming, and session continuity.

**Target features:**
- Full keyboard navigation (arrows, Space, Delete/Shift+Delete, type-ahead jump)
- Dark/light theme following Windows system setting with in-app override toggle
- Remember and auto-resume last browsed folder on launch

## Requirements

### Validated

- ✓ User can browse the file system in a collapsible tree view — v1.0 (HierarchicalDataTemplate with expand/collapse, IsExpanded TwoWay binding)
- ✓ User can multi-select folders via checkboxes — v1.0 (tri-state IsChecked with parent/child propagation)
- ✓ Tree view shows folder size, file count, and last modified date per folder — v1.0 (recursive totals, column layout with sorting)
- ✓ User can sort the tree by size, last modified date, and name — v1.0 (per-level CollectionViewSource sort, direction toggle)
- ✓ User can choose between permanent delete and move to Recycle Bin — v1.0 (DeleteService with RecycleOption)
- ✓ Before permanent delete, a confirmation dialog shows selected count and size and requires explicit approval — v1.0 (ConfirmDeleteDialog)
- ✓ Batch deletion executes on all selected folders at once with per-folder progress — v1.0 (ExecuteDeleteBatchAsync + IProgress<DeleteProgressReport>)
- ✓ Deletion errors are collected silently and shown in a results summary after the batch — v1.0 (TryDeleteWithRetry + ErrorDetailDialog)
- ✓ Protected system paths (Windows, Program Files, AppData) cannot be selected for deletion — v1.0 (SafetyService exact-path denylist, two-layer guard)
- ✓ Access-denied folders during scan appear as greyed-out nodes with a lock icon — v1.0 (FolderNode.CreateDenied, AddDeniedNodesToTree)

### Active (v1.1 scope)

- [ ] Full keyboard navigation (arrows, Space, Delete/Shift+Delete, type-ahead) — PLSH-01
- [ ] Dark/light theme with system-follow and in-app override toggle — PLSH-02
- [ ] Remember last scan root and auto-resume on launch — PLSH-03

### Future (v1.2+)

- [ ] Excluded path/pattern filter (skip node_modules, .git, bin, obj) — PWRU-01
- [ ] Undo last Recycle Bin delete (restore from shell) — PWRU-02

### Out of Scope

- File-level selection/deletion — folder-level only for this tool
- Scheduled or automated deletion — manual trigger only
- Mac/Linux support — Windows only (WPF)
- Network drive browsing — UNC paths and Recycle Bin behavior differ significantly
- Duplicate file finder — separate product category
- Registry cleaner — no benefit in modern Windows; system damage risk
- Cloud storage integration — out-of-scope dependencies for v1

## Context

- Windows desktop app — targets everyday Windows users dealing with general folder clutter
- Tree view is the primary navigation metaphor (familiar, low learning curve)
- Safety is important: permanent deletes require confirmation; Recycle Bin does not
- v1.0 shipped 2026-02-27 — ~1,900 LOC C# + XAML across 15 source files

## Constraints

- **Platform**: Windows only — native Windows behavior expected (Recycle Bin, file system paths)
- **UI**: Tree view with checkboxes as the core interaction pattern
- **Framework**: WPF + .NET 9 + CommunityToolkit.Mvvm 8.3.2

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Both Recycle Bin and permanent delete | User wants flexibility per-operation | ✓ Good — two toolbar buttons, no modal for recycle |
| Confirmation only for permanent delete | Recycle Bin is recoverable; permanent is not | ✓ Good — ConfirmDeleteDialog blocks permanent; recycle is one-click |
| Exact-path denylist (Contains, not StartsWith) | Subfolders of protected paths should remain selectable | ✓ Good — C:\Windows protected; C:\Windows\Temp selectable |
| Two-layer safety (selection + pre-delete) | Defense-in-depth; UI guard + programmatic guard | ⚠ Revisit — Layer 2 (FilterSafePaths) not wired in v1.0; Layer 1 sufficient |
| Two-pass scan (shallow depth-3 + deep continuation) | Show tree immediately, fill in deep nodes in background | ✓ Good — UI responsive from first scan report |
| ManualResetEventSlim pause gate | Pause/resume without thread abort; token always passed | ✓ Good — pause works cleanly; cancel-while-paused handled |
| CommunityToolkit.Mvvm 8.3.2 pinned | 8.4.x requires LangVersion=preview | ✓ Good — stable, no preview flags |
| Synchronous ScanService + Task.Run in ViewModel | Service testable without async infrastructure | ✓ Good — matches DeleteService pattern |
| IProgress<T> on UI thread before Task.Run | Captures WPF SynchronizationContext for marshal | ✓ Good — no Dispatcher.Invoke needed |
| Per-level CollectionViewSource sort | Sort within each level independently | ✓ Good — siblings sorted relative to each other |
| VirtualizingStackPanel + CanContentScroll=True | Required for WPF virtualization to engage (dotnet/wpf#1962) | ✓ Good — large trees scroll smoothly |
| SharedSizeGroup="cbx" + custom ControlTemplate | Column alignment between header and HierarchicalDataTemplate rows | ✓ Good — pixel-perfect alignment; complex but necessary |

---
*Last updated: 2026-02-28 after v1.1 milestone started*
