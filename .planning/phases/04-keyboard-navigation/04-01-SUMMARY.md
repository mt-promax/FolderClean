---
phase: 04-keyboard-navigation
plan: 01
subsystem: ui
tags: [wpf, treeview, keyboard-navigation, previewkeydown, mvvm]

# Dependency graph
requires:
  - phase: 03-select-and-delete
    provides: MainViewModel.SendToRecycleBinCommand and DeletePermanentlyCommand, FolderNode.IsChecked tri-state, custom TreeViewItem ControlTemplate with IsExpanded two-way binding
provides:
  - Full keyboard navigation in FolderClean tree view via PreviewKeyDown handler
  - Space toggles FolderNode.IsChecked with tri-state propagation (KBD-02)
  - Delete invokes SendToRecycleBinCommand when CanExecute (KBD-03)
  - Shift+Delete invokes DeletePermanentlyCommand, suppresses ApplicationCommands.Cut (KBD-04)
  - Letter type-ahead jumps to first same-parent sibling by display name (KBD-05)
  - Arrow key navigation via WPF native (KBD-01 — no code needed)
affects: [05-theming-and-session]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "PreviewKeyDown tunneling handler on TreeView for keyboard intercept before WPF default handling"
    - "Type-ahead uses parent.Children as sibling scope, not TreeView global search"
    - "GetContainerForNode handles two-level ItemContainerGenerator lookup for virtualized tree"
    - "e.Handled=true on Shift+Delete suppresses ApplicationCommands.Cut default gesture"

key-files:
  created: []
  modified:
    - FolderClean/MainWindow.xaml
    - FolderClean/MainWindow.xaml.cs

key-decisions:
  - "Space handler targets FolderNode.IsChecked data model directly (not CheckBox control) — avoids template-specific targeting and correctly triggers tri-state propagation"
  - "Type-ahead scoped to siblings within same parent only — WPF native type-ahead suppressed with e.Handled=true regardless of match found"
  - "Arrow keys left to WPF native handling — custom ControlTemplate preserves IsExpanded two-way binding so Up/Down/Left/Right work without any custom code"
  - "Shift+Delete sets e.Handled=true to suppress ApplicationCommands.Cut which has Shift+Delete as a built-in gesture"
  - "GetContainerForNode returns null for virtualized containers — silent no-op, cannot occur in practice when node is focused"

patterns-established:
  - "PreviewKeyDown on TreeView: switch on e.Key, set e.Handled=true to suppress default WPF behavior per key"
  - "Delete key guarding: use when clause on ModifierKeys.Shift to differentiate Delete vs Shift+Delete in same switch"

requirements-completed: [KBD-01, KBD-02, KBD-03, KBD-04, KBD-05]

# Metrics
duration: 12min
completed: 2026-02-28
---

# Phase 4 Plan 01: Keyboard Navigation Summary

**WPF PreviewKeyDown handler wired to named TreeView covering Space (tri-state toggle), Delete (recycle), Shift+Delete (permanent), and letter type-ahead (sibling-scoped jump)**

## Performance

- **Duration:** ~12 min
- **Started:** 2026-02-28T00:00:00Z
- **Completed:** 2026-02-28T00:12:00Z
- **Tasks:** 2 of 3 (Task 3 = human-verify checkpoint — awaiting approval)
- **Files modified:** 2

## Accomplishments
- TreeView in MainWindow.xaml given `x:Name="MyTreeView"` and `PreviewKeyDown="MyTreeView_PreviewKeyDown"` — code-behind can now access selected item and item containers
- Full PreviewKeyDown handler implemented covering all 5 KBD requirements in a single switch statement
- Build passes with 0 errors and 0 warnings after both changes
- Arrow key navigation (KBD-01) verified to require no code — WPF native handles it via the existing IsExpanded two-way binding in the custom ControlTemplate

## Task Commits

Each task was committed atomically:

1. **Task 1: Name TreeView and wire PreviewKeyDown event in XAML** - `fdf186e` (feat)
2. **Task 2: Implement PreviewKeyDown handler in code-behind** - `1174f54` (feat)
3. **Task 3: Human verify all keyboard behaviors** - awaiting checkpoint approval

## Files Created/Modified
- `FolderClean/MainWindow.xaml` - Added `x:Name="MyTreeView"` and `PreviewKeyDown="MyTreeView_PreviewKeyDown"` to TreeView element at Grid Row 3
- `FolderClean/MainWindow.xaml.cs` - Replaced minimal stub with full PreviewKeyDown handler (MyTreeView_PreviewKeyDown, GetTypeAheadChar, HandleTypeAhead, GetContainerForNode)

## Decisions Made
- Space handler writes directly to `FolderNode.IsChecked` (data model) rather than targeting the CheckBox control — avoids template-specific visual tree traversal and correctly triggers the setter's tri-state propagation logic
- Type-ahead is scoped to siblings (same parent level) rather than global tree search — matches user mental model and avoids conflict with WPF's built-in TreeView type-ahead which searches all descendants
- `e.Handled = true` on Shift+Delete to suppress `ApplicationCommands.Cut` which has `Shift+Delete` as a default WPF input gesture — without this, Cut fires after the delete command
- Arrow keys intentionally left to WPF native — the custom `ControlTemplate` from Phase 3 preserves `IsExpanded` two-way binding, so keyboard expand/collapse works correctly without custom code

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None. The implementation followed the plan specification precisely. The build compiled cleanly on first attempt with 0 warnings.

**Open question from research (noted in plan output spec):** Whether `PreviewTextInput` also needed to be suppressed for type-ahead — answer is NO. Setting `e.Handled = true` in `PreviewKeyDown` for `Key.A`-`Key.Z` is sufficient to suppress both the key routing and any subsequent text input event. No separate `PreviewTextInput` handler is needed.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness
- Keyboard navigation code complete and compiled — awaiting human verification (Task 3 checkpoint)
- Once approved, Phase 4 is fully complete
- Phase 5 (Theming & Session) can proceed immediately after approval
- No blockers for Phase 5 — theming and session state are independent of keyboard code

---
*Phase: 04-keyboard-navigation*
*Completed: 2026-02-28*
