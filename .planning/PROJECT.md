# FolderClean

## What This Is

A Windows desktop application for cleaning up folder clutter. Users browse their file system via a tree view (similar to Windows File Explorer), multi-select subfolders they want to remove, and batch delete them — either permanently or to the Recycle Bin.

## Core Value

Select multiple folders at once and delete them in one action — eliminating the tedium of removing them one by one through File Explorer.

## Requirements

### Validated

(None yet — ship to validate)

### Active

- [ ] User can browse the file system in a collapsible tree view
- [ ] User can multi-select folders via checkboxes
- [ ] Tree view shows folder size and file count per folder
- [ ] User can choose between permanent delete and move to Recycle Bin
- [ ] Before permanent delete, a summary screen shows selected folders and prompts confirmation
- [ ] Batch deletion executes on all selected folders at once

### Out of Scope

- File-level selection/deletion — folder-level only for this tool
- Scheduled or automated deletion — manual trigger only
- Mac/Linux support — Windows only for now

## Context

- Windows desktop app — targets everyday Windows users dealing with general folder clutter
- Tree view is the primary navigation metaphor (familiar, low learning curve)
- Safety is important: permanent deletes require a summary + confirmation; Recycle Bin does not

## Constraints

- **Platform**: Windows only — native Windows behavior expected (Recycle Bin, file system paths)
- **UI**: Tree view with checkboxes as the core interaction pattern

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Both Recycle Bin and permanent delete | User wants flexibility per-operation | — Pending |
| Summary + confirm only for permanent delete | Recycle Bin is recoverable, permanent is not | — Pending |

---
*Last updated: 2026-02-24 after initialization*
