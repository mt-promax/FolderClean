---
phase: 04-keyboard-navigation
plan: 01
subsystem: ui
tags: [wpf, treeview, keyboard-navigation, previewkeydown, type-ahead, tri-state, mvvm]

# Dependency graph
requires:
  - phase: 03-select-and-delete
    provides: "MainViewModel.SendToRecycleBinCommand and DeletePermanentlyCommand, FolderNode.IsChecked tri-state propagation, custom TreeViewItem ControlTemplate with IsExpanded two-way binding"
provides:
  - "Full keyboard navigation in FolderClean tree view via single PreviewKeyDown handler"
  - "Space toggles FolderNode.IsChecked with tri-state propagation (KBD-02)"
  - "Delete invokes SendToRecycleBinCommand when CanExecute (KBD-03)"
  - "Shift+Delete invokes DeletePermanentlyCommand, suppresses ApplicationCommands.Cut (KBD-04)"
  - "Letter type-ahead cycles through same-parent siblings by display name, wraps on repeat (KBD-05)"
  - "Arrow key navigation via WPF native (KBD-01 — no code needed)"
affects: [05-theming-and-session]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "PreviewKeyDown tunneling handler on named TreeView for keyboard intercept before WPF default handling"
    - "Space targets FolderNode.IsChecked data model directly — avoids template-specific visual tree traversal"
    - "Type-ahead uses parent.Children as sibling scope, not TreeView global search; e.Handled=true suppresses WPF native"
    - "GetContainerForNode walks full ancestor chain level-by-level via each node's own ItemContainerGenerator"
    - "Focusable=False on CheckBox in ControlTemplate prevents arrow key focus from entering the checkbox"
    - "e.Handled=true on Shift+Delete suppresses ApplicationCommands.Cut default gesture"

key-files:
  created: []
  modified:
    - FolderClean/MainWindow.xaml
    - FolderClean/MainWindow.xaml.cs

key-decisions:
  - "Space handler targets FolderNode.IsChecked data model directly (not CheckBox control) — avoids template-specific targeting and correctly triggers tri-state propagation"
  - "Type-ahead scoped to siblings within same parent only — WPF native type-ahead suppressed with e.Handled=true regardless of match found"
  - "Type-ahead cycles through multiple matches on repeated keypress — standard UX behavior missing from plan spec"
  - "Arrow keys left to WPF native handling — custom ControlTemplate preserves IsExpanded two-way binding so Up/Down/Left/Right work without custom code"
  - "Shift+Delete sets e.Handled=true to suppress ApplicationCommands.Cut (built-in Shift+Delete gesture)"
  - "GetContainerForNode recursively walks ancestor chain for correct container resolution at any nesting depth"
  - "CheckBox Focusable=False prevents first arrow key press from landing inside checkbox instead of moving to next node"

patterns-established:
  - "PreviewKeyDown on TreeView: switch on e.Key, set e.Handled=true to suppress default WPF behavior per key"
  - "Delete key guarding: use when clause on ModifierKeys.Shift to differentiate Delete vs Shift+Delete in same switch"
  - "Container resolution: walk ItemContainerGenerator chain from root downward, return null on first missing container"
  - "Focusable=False on template controls that should not participate in arrow-key focus navigation"

requirements-completed: [KBD-01, KBD-02, KBD-03, KBD-04, KBD-05]

# Metrics
duration: ~30min
completed: 2026-02-28
---

# Phase 4 Plan 01: Keyboard Navigation Summary

**WPF PreviewKeyDown handler on named TreeView covering Space (tri-state toggle), Delete (recycle), Shift+Delete (permanent delete), and letter type-ahead cycling through same-parent siblings — all 5 KBD requirements human-verified**

## Performance

- **Duration:** ~30 min (including human verification and post-checkpoint auto-fixes)
- **Started:** 2026-02-28T03:00:00Z
- **Completed:** 2026-02-28T05:07:19Z
- **Tasks:** 3 (2 auto + 1 human-verify checkpoint — approved)
- **Files modified:** 2

## Accomplishments

- TreeView named `MyTreeView` with `PreviewKeyDown` wired — code-behind accesses selected item and item containers
- Full PreviewKeyDown handler covering all 5 KBD requirements in a single switch statement
- Build passes with 0 errors and 0 warnings
- Two bugs discovered during human verification and auto-fixed before approval (arrow-key double-press, type-ahead depth)
- Type-ahead enhanced to cycle through multiple matches on repeated keypress (beyond plan spec)
- Human verification approved — all 5 behaviors confirmed working in the running app

## Task Commits

Each task was committed atomically:

1. **Task 1: Name TreeView and wire PreviewKeyDown event in XAML** - `fdf186e` (feat)
2. **Task 2: Implement PreviewKeyDown handler in code-behind** - `1174f54` (feat)
3. **Task 3: Human verify all keyboard behaviors** - `7a30a5e` (docs — checkpoint pause commit)

Post-checkpoint auto-fixes applied before human approval:
- `dd73542` — fix: arrow key double-press (Focusable=False on CheckBox) and type-ahead container resolution (recursive GetContainerForNode)
- `2678edf` — feat: cycle type-ahead through multiple matches on repeated key press

## Files Created/Modified

- `FolderClean/MainWindow.xaml` - Added `x:Name="MyTreeView"` and `PreviewKeyDown="MyTreeView_PreviewKeyDown"` to TreeView; added `Focusable="False"` to CheckBox in item ControlTemplate
- `FolderClean/MainWindow.xaml.cs` - Replaced minimal stub with full PreviewKeyDown handler: `MyTreeView_PreviewKeyDown`, `GetTypeAheadChar`, `HandleTypeAhead`, `GetContainerForNode`

## Decisions Made

- **Space targets FolderNode.IsChecked directly** (not the CheckBox UI control): avoids template-specific visual tree traversal and correctly triggers tri-state propagation through the data model setter, which propagates downward to children and bubbles upward to parent automatically.

- **Type-ahead cycles on repeat**: if the focused node already matches the typed letter, pressing the same key advances to the next matching sibling and wraps around. The original plan specified "jump to first sibling" — the cycle behavior is standard type-ahead UX and was added as a deviation during implementation.

- **GetContainerForNode walks full ancestor chain**: the original two-level implementation (root generator → parent container → target) broke for nodes nested 3+ levels deep. The fix builds the full ancestor path from root to parent and walks down level-by-level using each TreeViewItem's own `ItemContainerGenerator`.

- **Focusable=False on CheckBox**: the first Down-arrow press moved keyboard focus from a TreeViewItem into the CheckBox inside its ControlTemplate, requiring a second press to advance to the next node. `Focusable="False"` excludes the CheckBox from WPF's arrow-key focus cycle.

- **Arrow keys left to WPF native**: the custom ControlTemplate from Phase 3 preserves `IsExpanded` two-way binding, so keyboard expand/collapse works correctly without any custom code.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Arrow key required double-press to move between nodes**
- **Found during:** Task 3 — human verification
- **Issue:** First Down-arrow press moved keyboard focus from the TreeViewItem into the CheckBox control inside its ControlTemplate. A second press was required to actually advance to the next node.
- **Fix:** Added `Focusable="False"` to the CheckBox in the item DataTemplate in `MainWindow.xaml`. This excludes the CheckBox from WPF's arrow-key focus cycle entirely.
- **Files modified:** `FolderClean/MainWindow.xaml`
- **Verification:** Arrow keys now move between nodes on a single keypress. Human-verified.
- **Committed in:** `dd73542`

**2. [Rule 1 - Bug] GetContainerForNode failed for nodes nested 3+ levels deep**
- **Found during:** Task 3 — human verification
- **Issue:** The original two-level implementation called `MyTreeView.ItemContainerGenerator.ContainerFromItem(parent)` directly. This returns null for any parent that is not a direct child of the TreeView root — making type-ahead fail silently at depth > 2.
- **Fix:** Rewrote `GetContainerForNode` to build the full ancestor path from root to the immediate parent, then walk down level-by-level using each TreeViewItem's own `ItemContainerGenerator`. Returns null on the first missing (virtualized) container — silent no-op.
- **Files modified:** `FolderClean/MainWindow.xaml.cs`
- **Verification:** Type-ahead now correctly jumps to nodes at any nesting depth. Human-verified.
- **Committed in:** `dd73542`

**3. [Rule 2 - Missing UX] Type-ahead cycles through multiple matches instead of always jumping to first**
- **Found during:** Task 3 — human verification
- **Issue:** The plan specified "jump to first sibling starting with that letter." When multiple siblings share the same first letter, the user cannot reach the second or third match without using arrow keys. This is standard type-ahead UX behavior missing from the original spec.
- **Fix:** `HandleTypeAhead` now collects all matching siblings. If the currently focused node is already a match, it advances to the next match (wrapping around). If not currently on a match, jumps to the first match.
- **Files modified:** `FolderClean/MainWindow.xaml.cs`
- **Verification:** Repeated key presses cycle through all siblings matching that letter and wrap back to first. Human-verified.
- **Committed in:** `2678edf`

---

**Total deviations:** 3 auto-fixed (2 bugs, 1 missing UX behavior)
**Impact on plan:** All three fixes were necessary for correct, usable keyboard navigation. Bug 1 and Bug 2 were correctness issues discovered during human verification. Deviation 3 is standard type-ahead UX that the plan underspecified. No scope creep.

## Issues Encountered

- **WPF PreviewTextInput vs. PreviewKeyDown for type-ahead**: The plan left open whether `PreviewTextInput` also needed suppression. In practice, `PreviewKeyDown` with `e.Handled = true` is sufficient — `PreviewTextInput` does not fire for letter keys when `PreviewKeyDown` marks them handled. No additional suppression was needed.

- **Shift+Delete and ApplicationCommands.Cut**: WPF registers `Shift+Delete` as a default gesture for `ApplicationCommands.Cut`. Setting `e.Handled = true` in `PreviewKeyDown` (tunneling event) successfully suppresses the Cut command before it routes. No `InputBinding` removal needed.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

- All 5 KBD requirements (KBD-01 through KBD-05) complete and human-verified
- `MainWindow.xaml.cs` is now non-trivial — Phase 5 should be aware it has a live PreviewKeyDown handler
- The `Focusable="False"` pattern on template controls is now established — apply to any future interactive template controls that should not participate in arrow-key navigation
- Phase 5 (Theming & Session) can proceed immediately — keyboard code has no dependency on theming

---
*Phase: 04-keyboard-navigation*
*Completed: 2026-02-28*
