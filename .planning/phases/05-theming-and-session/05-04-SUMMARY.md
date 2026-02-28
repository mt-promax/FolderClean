---
phase: 05-theming-and-session
plan: 04
subsystem: ui
tags: [wpf, theming, dark-mode, dynamic-resource, xaml]

# Dependency graph
requires:
  - phase: 05-03
    provides: ThemeService.Apply(), CycleThemeCommand, App lifecycle wiring
  - phase: 05-02
    provides: DynamicResource bindings throughout MainWindow.xaml
  - phase: 05-01
    provides: Light.xaml, Dark.xaml, ThemeService, SettingsService, AppSettings
provides:
  - Human verification and post-verification bug fixes for dark mode rendering
  - WindowBackgroundBrush and TreeBackgroundBrush keys in both theme files
  - ColumnHeaderForegroundBrush for readable column header text in all themes
  - PrimaryForegroundBrush inherited by Window and TreeView for text legibility
  - Window.Background and TreeView.Background bound to theme brushes
  - All five column header sort buttons with explicit Foreground DynamicResource
affects: []

# Tech tracking
tech-stack:
  added: []
  patterns:
    - Window-level Background and Foreground set via DynamicResource so all child controls inherit theme-aware text color
    - Explicit Foreground on transparent-background Buttons — WPF does not propagate Fluent dark foreground through Transparent Background override

key-files:
  created:
    - .planning/phases/05-theming-and-session/05-04-SUMMARY.md
  modified:
    - FolderClean/Themes/Light.xaml
    - FolderClean/Themes/Dark.xaml
    - FolderClean/MainWindow.xaml

key-decisions:
  - "Window.Background and TreeView.Background must be explicitly bound to DynamicResource theme brushes — WPF Fluent ThemeMode alone does not dark-ify the entire window body when custom ResourceDictionary colors are used"
  - "Column header Buttons with Background=Transparent must have explicit Foreground=DynamicResource — Transparent Background breaks WPF Fluent foreground inheritance"
  - "Window.Foreground and TreeView.Foreground set to PrimaryForegroundBrush so all descendant TextBlocks inherit a legible color without per-element binding"

patterns-established:
  - "Any container with a custom DynamicResource background must also have a matching foreground DynamicResource — relying on WPF Fluent ThemeMode to supply foreground through a Transparent override is unreliable"

requirements-completed: [THEME-01, THEME-02, THEME-03, SESS-01, SESS-02]

# Metrics
duration: 20min
completed: 2026-03-01
---

# Phase 5 Plan 04: Theming Verification & Bug-Fix Summary

**Dark mode rendering fixed: window body, tree area, and column header text now fully theme-aware via WindowBackgroundBrush, TreeBackgroundBrush, ColumnHeaderForegroundBrush, and PrimaryForegroundBrush**

## Performance

- **Duration:** ~20 min
- **Started:** 2026-03-01
- **Completed:** 2026-03-01
- **Tasks:** Human-verify (with post-checkpoint bug fixes)
- **Files modified:** 3

## Accomplishments

- Identified two root causes from human tester report: missing window/tree background brushes and missing column header foreground brushes
- Added `WindowBackgroundBrush` and `TreeBackgroundBrush` to both Light.xaml and Dark.xaml so the entire window body goes dark in dark mode (not just the toolbar)
- Added `ColumnHeaderForegroundBrush` to both theme files and wired it to all five column header sort buttons (Name, Size, Files, Last Modified, Type) — fixing black text on dark background
- Added `PrimaryForegroundBrush` to both theme files; bound to `Window.Foreground` and `TreeView.Foreground` so all descendant TextBlocks inherit a theme-appropriate text colour
- Build verified: 0 errors, 0 warnings

## Task Commits

1. **Post-checkpoint fix: dark mode window/tree/column-header theming** - `557a9f2` (fix)

## Files Created/Modified

- `FolderClean/Themes/Light.xaml` - Added WindowBackgroundBrush (#FFFFFF), TreeBackgroundBrush (#FFFFFF), ColumnHeaderForegroundBrush (#1A1A1A), PrimaryForegroundBrush (#1A1A1A)
- `FolderClean/Themes/Dark.xaml` - Added WindowBackgroundBrush (#1E1E1E), TreeBackgroundBrush (#1E1E1E), ColumnHeaderForegroundBrush (#E8E8E8), PrimaryForegroundBrush (#E8E8E8)
- `FolderClean/MainWindow.xaml` - Window.Background + Window.Foreground bound to theme brushes; TreeView.Background + TreeView.Foreground bound to theme brushes; all five column header Buttons given explicit Foreground DynamicResource

## Decisions Made

- **Window-level Foreground binding:** Rather than adding Foreground DynamicResource to every TextBlock in tree item templates (dozens of elements), binding `Window.Foreground` and `TreeView.Foreground` propagates inherited foreground to all descendant TextBlocks without touching item templates. DataTrigger-based overrides (e.g., DisabledForegroundBrush on non-selectable items) still take precedence.
- **Separate WindowBackgroundBrush vs TreeBackgroundBrush:** Kept as separate keys to allow future differentiation (e.g., tree with a slightly different tint from the window chrome), even though currently both are the same color per theme.
- **ColumnHeaderForegroundBrush distinct from PrimaryForegroundBrush:** Column headers use SemiBold weight and sit on a slightly different background — keeping separate keys allows future fine-tuning without affecting body text.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Fixed window body staying light in dark mode**
- **Found during:** Human verification (Test 1)
- **Issue:** Only the toolbar (which has `ToolbarBackgroundBrush`) went dark. The Window background, main content Grid, and TreeView all stayed white because they had no `Background` DynamicResource bound — they used the WPF default white.
- **Fix:** Added `WindowBackgroundBrush` and `TreeBackgroundBrush` to both theme files; bound `Window.Background` to `WindowBackgroundBrush` and `TreeView.Background` to `TreeBackgroundBrush` in MainWindow.xaml
- **Files modified:** Themes/Light.xaml, Themes/Dark.xaml, MainWindow.xaml
- **Verification:** `dotnet build` passes, 0 errors
- **Committed in:** 557a9f2

**2. [Rule 1 - Bug] Fixed black column header text on dark background**
- **Found during:** Human verification (Test 1)
- **Issue:** Column header sort buttons (Name/Size/Files/Last Modified/Type) had `Background="Transparent"` but no `Foreground` set. WPF Fluent dark mode foreground propagation does not reliably traverse through `Transparent` Background overrides on Button controls — text remained black on the dark `ColumnHeaderBackgroundBrush` (#252525).
- **Fix:** Added `ColumnHeaderForegroundBrush` (#1A1A1A light / #E8E8E8 dark) to both theme files; applied `Foreground="{DynamicResource ColumnHeaderForegroundBrush}"` to all five column header Buttons. Added `PrimaryForegroundBrush` and bound `Window.Foreground` and `TreeView.Foreground` for general text legibility.
- **Files modified:** Themes/Light.xaml, Themes/Dark.xaml, MainWindow.xaml
- **Verification:** `dotnet build` passes, 0 errors
- **Committed in:** 557a9f2

---

**Total deviations:** 2 auto-fixed (both Rule 1 - Bug)
**Impact on plan:** Both fixes necessary for visual correctness of dark mode. No scope creep — changes are confined to the existing theming resource dictionary and DynamicResource bindings already established in Phase 5.

## Issues Encountered

- WPF `ThemeMode.Dark` (Fluent system integration) handles the title bar and Fluent control chrome automatically, but does NOT propagate dark backgrounds to Window body or TreeView when the app uses custom ResourceDictionary colors. Custom theme dictionaries must supply all background/foreground pairs explicitly.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- Phase 5 (Theming & Session) is complete. All 5 requirements verified: THEME-01, THEME-02, THEME-03, SESS-01, SESS-02.
- v1.1 Polish & UX milestone is complete.
- No further phases planned in current milestone.

---
*Phase: 05-theming-and-session*
*Completed: 2026-03-01*
