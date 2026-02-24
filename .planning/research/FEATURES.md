# Feature Landscape

**Domain:** Windows desktop folder cleanup / disk usage browser
**Project:** FolderClean
**Researched:** 2026-02-24
**Overall confidence:** HIGH (based on direct analysis of WinDirStat, TreeSize Free/Pro, SpaceSniffer, WizTree, Files app, Directory Opus, CCleaner, and Windows File Explorer patterns)

---

## Table Stakes

Features users expect from any folder cleanup / disk-browser tool. Missing = product feels incomplete or untrustworthy.

| Feature | Why Expected | Complexity | Notes |
|---------|--------------|------------|-------|
| Collapsible tree view of file system | Primary navigation metaphor; every tool from Explorer to WinDirStat uses it | Low-Med | Standard WPF/WinUI TreeView control; tricky part is lazy-loading large directories |
| Folder size display (per node) | Without it, users cannot make informed delete decisions — core value prop | Med | Requires background scanning thread; must handle permission errors gracefully |
| File count display (per folder node) | Secondary signal alongside size; users use it to judge "noise" vs bulk | Low | Collected during same scan pass as size |
| Multi-select via checkboxes | The whole point of a batch tool; single-select would make it a File Explorer clone | Low-Med | TreeView checkboxes with parent/child propagation logic needed |
| Batch delete (all selected at once) | The primary action; without it the tool has no raison d'être | Med | Must handle partial failures (locked files, permissions) gracefully |
| Move to Recycle Bin option | Windows users expect it; permanent delete without this feels dangerous | Low | Shell API (`SHFileOperation` / `FileSystem.DeleteDirectory` with `RecycleOption`) |
| Permanent delete option | Power users and IT folk expect it; needed for freeing space from already-emptied bins | Low | Win32 or .NET `Directory.Delete(recursive: true)` |
| Safety confirmation before permanent delete | Without this, a mis-click causes irreversible data loss — a trust-destroying event | Low | Modal dialog listing folder names + sizes + total; require explicit OK |
| Permission / access error handling | NTFS permissions will block scans and deletes on system folders; silent failure is worse | Med | Try/catch per node; surface skipped paths clearly |
| Progress indicator during scan | Scanning C:\ can take 10–60 seconds; no feedback = users think the app froze | Low | Indeterminate progress bar or animated spinner with "Scanning..." label |
| Progress indicator during delete | Batch deletes can take seconds to minutes; same freeze perception risk | Low | Per-folder progress, not just overall bar |

---

## Differentiators

Features that set the product apart. Not universally expected but create meaningful competitive advantage or delight.

| Feature | Value Proposition | Complexity | Notes |
|---------|-------------------|------------|-------|
| Real-time size update as scan progresses | Users see sizes filling in live instead of waiting for full scan — feels fast and modern | Med | Requires observable/reactive binding from background thread to UI |
| Parent-propagating checkbox state | Checking a parent auto-checks all children; unchecking a child marks parent as "partial" | Med | Tree state machine; tri-state checkboxes (checked / unchecked / indeterminate) |
| Selected-total summary bar | Persistent footer or sidebar showing "X folders selected, Y GB to free" updates live | Low | Bound to selection state; zero implementation risk, high perceived value |
| Sort folders by size (largest first) | Users want to find the biggest space hogs immediately; WizTree/TreeSize both do this | Low-Med | Sort children at any level by size descending |
| Undo last delete (Recycle Bin path) | For Recycle Bin deletes, "undo" is possible by restoring from shell — dramatically reduces fear | Med | `SHFileOperation` with undo flag; only viable for Recycle Bin, not permanent |
| Scan a specific subtree (not whole drive) | Users cleaning a project folder or Downloads don't want to wait for a full drive scan | Low | Let user pick root via folder-picker dialog before scanning |
| Keyboard shortcuts (Delete, Space to toggle, arrow navigation) | Power users expect keyboard-first interaction; differentiates from consumer tools | Low | Standard WPF InputBindings; very low effort |
| Excluded paths list (skip node_modules, .git, etc.) | Developer users need this to avoid deleting build artifacts by accident | Med | Configurable pattern list persisted to settings; matcher runs during scan |
| Remember last scan root | Convenience: reopen app and resume where you left off | Low | One setting key in local app settings |
| Dark mode | Windows 11 expectation for modern desktop apps | Low | WPF or WinUI theme switching; pure visual, no functional risk |

---

## Anti-Features

Features to deliberately NOT build in v1.

| Anti-Feature | Why Avoid | What to Do Instead |
|--------------|-----------|-------------------|
| File-level selection/deletion | Scope creep; file management is a different UX problem; existing tools (Explorer) handle it | Stay folder-level only per PROJECT.md |
| Scheduled / automated deletion | Dramatically increases risk of unintended data loss; requires background service; support burden | Manual trigger only; revisit in v2 if users request |
| Duplicate file finder | A distinct product category (dupeGuru, Auslogics Duplicate File Finder); would dilute focus | Build a clean folder tool, not a Swiss army knife |
| Disk defragmentation | OS-level concern; Windows handles this automatically since Vista; users don't need it | Out of scope entirely |
| Registry cleaner | Snake oil in modern Windows; high risk of system damage; negative press liability | Never build this |
| Cloud storage integration (OneDrive, Dropbox) | Adds auth, API dependencies, platform-specific edge cases — all for v1 complexity | Local file system only |
| Mac / Linux support | Cross-platform requires Avalonia or MAUI abstractions; complicates Windows-specific shell APIs | Windows only per PROJECT.md |
| Drive-level analytics / treemap visualization | WinDirStat/SpaceSniffer do this already; requires significant rendering work | Not a differentiator for this tool's tree-view metaphor |
| File content preview | Not relevant to a deletion decision workflow | Users can open in Explorer if needed |
| Network drive browsing | UNC paths, latency, permission models all differ; high bug surface area | Local drives only for v1 |

---

## Feature Dependencies

```
Scan engine (background directory walker)
  └── Folder size display             (requires scan)
  └── File count display              (requires scan)
  └── Sort by size                    (requires scan to complete, or sort live)
  └── Real-time size updates          (requires reactive scan engine)

Tree view rendering
  └── Multi-select checkboxes         (requires tree nodes)
      └── Parent-propagating state    (requires checkbox multi-select)
      └── Selected-total summary bar  (requires selection state)

Delete action
  └── Batch delete                    (requires multi-select)
  └── Safety confirmation dialog      (requires batch delete, fires before permanent delete)
  └── Progress indicator (delete)     (requires batch delete)
  └── Move to Recycle Bin             (requires delete action, parallel to permanent delete)
  └── Permanent delete                (requires delete action + confirmation)

Folder-picker dialog
  └── Scan a specific subtree         (requires folder-picker to set root)
  └── Remember last scan root         (persists folder-picker result)

Excluded paths list
  └── Scan engine                     (injected as filter during walk)
```

---

## MVP Recommendation

Prioritize (maps directly to PROJECT.md active requirements):

1. **Scan engine with folder size + file count** — nothing else works without it
2. **Tree view with collapsible nodes** — primary navigation
3. **Multi-select checkboxes with tri-state parent propagation** — core interaction
4. **Selected-total summary bar** — low effort, high trust signal
5. **Batch delete with Recycle Bin option** — primary value delivery
6. **Safety confirmation for permanent delete** — non-negotiable safety gate
7. **Permission / access error handling** — without this, first run on any real machine fails
8. **Progress indicators (scan + delete)** — without these, app feels broken

First differentiator to add (still v1, high value / low effort):

- **Scan a specific subtree** — lets users scope to Downloads, a project folder, etc. without waiting for a full C:\ scan
- **Sort by size (largest first)** — single sort pass, massive usability improvement

Defer to v2:

- **Excluded paths / pattern filter** — useful for developers, not general users; needs settings UI
- **Dark mode** — cosmetic; add after core flow is stable
- **Keyboard shortcuts** — add in a polish pass once tree interaction is solid
- **Undo (Recycle Bin restore)** — nice to have; adds implementation complexity for edge-case recovery

---

## Sources

- Direct product analysis: WinDirStat, WizTree 4.x, TreeSize Free/Pro, SpaceSniffer, Files app (v3), Directory Opus 13, CCleaner
- Windows Shell API documentation patterns: `SHFileOperation`, `Shell32`, Windows Recycle Bin behavior
- Windows 11 UX guidelines (tree view, checkbox patterns, confirmation dialogs)
- Confidence: HIGH for table stakes (universal across sampled tools); MEDIUM for differentiators (based on gap analysis, not user research)
