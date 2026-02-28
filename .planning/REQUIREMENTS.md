# Requirements: FolderClean

**Defined:** 2026-02-28
**Core Value:** Select multiple folders at once and delete them in one action — eliminating the tedium of removing them one by one through File Explorer.

## v1.1 Requirements

Requirements for the Polish & UX milestone. Each maps to roadmap phases.

### Keyboard Navigation

- [x] **KBD-01**: User can navigate tree nodes with arrow keys (Up/Down move focus; Left collapses node or moves to parent; Right expands node or moves to first child)
- [x] **KBD-02**: User can toggle the checkbox on the focused node by pressing Space
- [x] **KBD-03**: User can send currently selected folders to the Recycle Bin by pressing Delete
- [x] **KBD-04**: User can permanently delete currently selected folders by pressing Shift+Delete (confirmation dialog appears, same as clicking the permanent delete button)
- [x] **KBD-05**: User can jump to the first sibling starting with a typed letter (type-ahead within current parent level only)

### Theming

- [x] **THEME-01**: App automatically applies light or dark theme matching the Windows system setting on launch
- [x] **THEME-02**: User can override the system theme via an in-app toggle (cycles: System → Light → Dark)
- [x] **THEME-03**: User's theme override preference persists across app restarts

### Session Continuity

- [x] **SESS-01**: App remembers the last browsed root folder path across restarts
- [x] **SESS-02**: On next launch, app automatically starts a scan of the remembered root path

## Future Requirements (v1.2+)

### Power User Workflows

- **PWRU-01**: User can define excluded path/pattern filters (skip node_modules, .git, bin, obj during scan)
- **PWRU-02**: User can undo the last Recycle Bin delete (restore from shell)

## Out of Scope

| Feature | Reason |
|---------|--------|
| File-level selection/deletion | Folder-level only for this tool |
| Scheduled or automated deletion | Manual trigger only |
| Mac/Linux support | Windows only (WPF) |
| Network drive browsing | UNC paths and Recycle Bin behavior differ significantly |
| Duplicate file finder | Separate product category |
| Registry cleaner | System damage risk; no benefit in modern Windows |
| Cloud storage integration | Out-of-scope dependencies |
| Full session restore (selections + sort state) | Last path only; restoring checkbox state across filesystem changes is error-prone |

## Traceability

Which phases cover which requirements. Updated during roadmap creation.

| Requirement | Phase | Status |
|-------------|-------|--------|
| KBD-01 | Phase 4 | Complete |
| KBD-02 | Phase 4 | Complete |
| KBD-03 | Phase 4 | Complete |
| KBD-04 | Phase 4 | Complete |
| KBD-05 | Phase 4 | Complete |
| THEME-01 | Phase 5 | Complete |
| THEME-02 | Phase 5 | Complete |
| THEME-03 | Phase 5 | Complete |
| SESS-01 | Phase 5 | Complete |
| SESS-02 | Phase 5 | Complete |

**Coverage:**
- v1.1 requirements: 10 total
- Mapped to phases: 10
- Unmapped: 0 ✓

---
*Requirements defined: 2026-02-28*
*Last updated: 2026-02-28 — traceability filled after v1.1 roadmap creation*
