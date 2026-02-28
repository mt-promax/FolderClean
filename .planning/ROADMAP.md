# Roadmap: FolderClean

## Milestones

- ✅ **v1.0 MVP** — Phases 1-3 (shipped 2026-02-27)
- ✅ **v1.1 Polish & UX** — Phases 4-5 (shipped 2026-03-01)

## Phases

<details>
<summary>✅ v1.0 MVP (Phases 1-3) — SHIPPED 2026-02-27</summary>

- [x] Phase 1: Foundation (3/3 plans) — completed 2026-02-25
- [x] Phase 2: Browse & Scan (4/4 plans) — completed 2026-02-26
- [x] Phase 3: Select & Delete (4/4 plans) — completed 2026-02-27

Full details: `.planning/milestones/v1.0-ROADMAP.md`

</details>

### ✅ v1.1 Polish & UX (SHIPPED 2026-03-01)

**Milestone Goal:** Improve day-to-day usability with keyboard navigation, adaptive theming, and session continuity.

- [x] **Phase 4: Keyboard Navigation** - Full arrow-key, Space, Delete, and type-ahead navigation in the tree (completed 2026-02-28)
- [x] **Phase 5: Theming & Session** - Dark/light theme with system-follow toggle and last-folder persistence (completed 2026-03-01)

## Phase Details

### Phase 4: Keyboard Navigation
**Goal**: Users can operate the entire tree without touching the mouse — navigating nodes, toggling selections, and triggering deletes from the keyboard
**Depends on**: Phase 3 (tree and delete infrastructure complete)
**Requirements**: KBD-01, KBD-02, KBD-03, KBD-04, KBD-05
**Success Criteria** (what must be TRUE):
  1. Pressing Up/Down moves focus between visible tree nodes; Left collapses an expanded node or moves to its parent; Right expands a collapsed node or moves to its first child
  2. Pressing Space on a focused node toggles its checkbox — checking an unchecked node and unchecking a checked node — with the same tri-state propagation as mouse clicks
  3. Pressing Delete sends the currently checked folders to the Recycle Bin without a confirmation dialog (same behavior as clicking the Recycle toolbar button)
  4. Pressing Shift+Delete on the focused node opens the permanent-delete confirmation dialog (same behavior as clicking the Permanent Delete toolbar button)
  5. Typing a letter while the tree has focus jumps to the first sibling (within the same parent) whose name starts with that letter
**Plans**: 1 plan

Plans:
- [x] 04-01-PLAN.md — Wire PreviewKeyDown handler for Space, Delete, Shift+Delete, and letter type-ahead (KBD-01 through KBD-05)

### Phase 5: Theming & Session
**Goal**: Users get a visually comfortable app that respects their Windows theme preference and resumes where they left off on every launch
**Depends on**: Phase 4
**Requirements**: THEME-01, THEME-02, THEME-03, SESS-01, SESS-02
**Success Criteria** (what must be TRUE):
  1. On first launch with no saved preference the app applies the light or dark color scheme that matches the current Windows system theme
  2. Clicking the theme toggle in the app cycles through System → Light → Dark modes and the UI redraws immediately with the selected palette
  3. After setting a theme override and restarting the app the selected theme is applied on launch — the override survives restarts
  4. After browsing a folder and closing the app the same root folder path is remembered — on next launch the app starts a scan of that path automatically without any user action
**Plans**: 4 plans

Plans:
- [x] 05-01-PLAN.md — Create AppSettings model, SettingsService, ThemeService, Light.xaml, and Dark.xaml (foundation layer)
- [x] 05-02-PLAN.md — Add ThemeMode to App.xaml, suppress WPF0001 in csproj, replace all hardcoded hex colors in MainWindow.xaml with DynamicResource keys
- [x] 05-03-PLAN.md — Wire App.xaml.cs lifecycle (OnStartup/OnExit), add CycleThemeCommand and StartScanFromPath to MainViewModel, add theme toggle button to toolbar
- [x] 05-04-PLAN.md — Human verify all 5 theming and session behaviors (system follow, toggle, persistence, session restore)

## Progress

| Phase | Milestone | Plans Complete | Status | Completed |
|-------|-----------|----------------|--------|-----------|
| 1. Foundation | v1.0 | 3/3 | Complete | 2026-02-25 |
| 2. Browse & Scan | v1.0 | 4/4 | Complete | 2026-02-26 |
| 3. Select & Delete | v1.0 | 4/4 | Complete | 2026-02-27 |
| 4. Keyboard Navigation | v1.1 | 1/1 | Complete | 2026-02-28 |
| 5. Theming & Session | v1.1 | 4/4 | Complete | 2026-03-01 |
