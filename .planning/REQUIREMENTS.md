# Requirements: FolderClean

**Defined:** 2026-02-24
**Core Value:** Select multiple folders at once and delete them in one action — eliminating the tedium of removing them one by one through File Explorer.

## v1 Requirements

### Navigation

- [x] **NAVG-01**: User can open a folder picker dialog to select a starting directory to scan
- [x] **NAVG-02**: User can browse folders in a collapsible tree view

### Scan & Display

- [x] **SCAN-01**: Tree view displays folder size per node
- [x] **SCAN-02**: Tree view displays file count per node
- [x] **SCAN-03**: Tree view displays last modified date and time per folder
- [x] **SCAN-04**: Progress indicator is shown while scanning is in progress
- [x] **SCAN-05**: Folder sizes update progressively in real-time as the scan proceeds

### Sorting

- [x] **SORT-01**: User can sort folders by size (largest first / smallest first)
- [x] **SORT-02**: User can sort folders by last modified date
- [x] **SORT-03**: User can sort folders by name (A–Z / Z–A)

### Selection

- [x] **SELC-01**: User can select multiple folders via checkboxes in the tree view
- [x] **SELC-02**: Checking a parent folder checks all its children; unchecking a child marks the parent as indeterminate (tri-state)
- [x] **SELC-03**: A summary bar shows total selected folder count and combined size to be freed

### Deletion

- [x] **DELT-01**: User can send selected folders to the Recycle Bin
- [x] **DELT-02**: User can permanently delete selected folders
- [x] **DELT-03**: Before permanent delete, a confirmation dialog lists all selected folders with sizes and requires explicit approval
- [x] **DELT-04**: Progress indicator is shown per folder during deletion
- [x] **DELT-05**: Deletion errors (permission denied, locked files) never pause or abort the process — all errors are collected silently and presented in a results summary only after all deletions complete

### Safety

- [x] **SAFE-01**: Protected system paths (e.g. C:\Windows, C:\Program Files, C:\Users\[user]\AppData) cannot be selected for deletion
- [x] **SAFE-02**: Access and permission errors during scan are handled gracefully — affected folders are skipped with a visible indicator, not a crash

## v2 Requirements

### Polish

- **PLSH-01**: Keyboard shortcuts (Delete key to delete, Space to toggle selection, arrow navigation)
- **PLSH-02**: Dark mode support
- **PLSH-03**: Remember last scan root directory across app restarts

### Power User

- **PWRU-01**: Excluded paths / pattern filter (e.g. skip node_modules, .git, bin, obj)
- **PWRU-02**: Undo last delete for Recycle Bin operations (restore from shell)

## Out of Scope

| Feature | Reason |
|---------|--------|
| File-level selection/deletion | Folder-level only; file management is a different UX problem |
| Network drive browsing | UNC paths, latency, and Recycle Bin behavior differ significantly |
| Scheduled/automated deletion | High data loss risk; manual trigger only |
| Duplicate file finder | Separate product category; would dilute focus |
| Registry cleaner | No benefit in modern Windows; system damage risk |
| Cloud storage integration | Out-of-scope dependencies for v1 |
| Mac/Linux support | WPF is Windows-only by design |

## Traceability

Which phases cover which requirements. Updated during roadmap creation.

| Requirement | Phase | Status |
|-------------|-------|--------|
| NAVG-01 | Phase 2 | Complete (02-03) |
| NAVG-02 | Phase 2 | Complete (02-01) |
| SCAN-01 | Phase 2 | Complete (02-01) |
| SCAN-02 | Phase 2 | Complete (02-01) |
| SCAN-03 | Phase 2 | Complete (02-01) |
| SCAN-04 | Phase 1 | Complete |
| SCAN-05 | Phase 1 | Complete |
| SORT-01 | Phase 2 | Complete (02-03) |
| SORT-02 | Phase 2 | Complete (02-03) |
| SORT-03 | Phase 2 | Complete (02-03) |
| SELC-01 | Phase 3 | Complete |
| SELC-02 | Phase 3 | Complete |
| SELC-03 | Phase 3 | Complete |
| DELT-01 | Phase 3 | Complete |
| DELT-02 | Phase 3 | Complete |
| DELT-03 | Phase 3 | Complete |
| DELT-04 | Phase 3 | Complete |
| DELT-05 | Phase 3 | Complete |
| SAFE-01 | Phase 1 | Complete |
| SAFE-02 | Phase 1 | Complete |

**Coverage:**
- v1 requirements: 20 total
- Mapped to phases: 20
- Unmapped: 0

---
*Requirements defined: 2026-02-24*
*Last updated: 2026-02-25 after 02-03 — NAVG-01, SORT-01, SORT-02, SORT-03 marked complete*
