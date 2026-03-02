# Project Retrospective

*A living document updated after each milestone. Lessons feed forward into future planning.*

---

## Milestone: v1.1 — Polish & UX

**Shipped:** 2026-03-01
**Phases:** 2 | **Plans:** 5 | **Commits:** 25

### What Was Built
- Full keyboard navigation in the tree view: arrow focus movement, Space checkbox toggle, Delete (Recycle Bin), Shift+Delete (permanent), type-ahead cycling through siblings
- Dark/light theming system with WPF ThemeMode=System integration, 10 semantic DynamicResource color tokens, and Light/Dark ResourceDictionaries
- Session continuity: app remembers last browsed folder and auto-scans it on next launch
- In-app theme toggle button cycling System→Light→Dark→System with immediate apply and persistence

### What Worked
- **One-plan phase for keyboard nav:** Phase 4 needed only 1 plan — the feature was well-bounded and the tree infrastructure from Phase 3 made it straightforward
- **DynamicResource token approach:** Using 10 named color tokens (WindowBackgroundBrush, PrimaryForegroundBrush, etc.) instead of per-element theming made the theming system maintainable
- **Human verification catching regressions:** The 05-04 verification step caught two real dark-mode rendering gaps (missing window background, column header foreground) that automated testing wouldn't have caught
- **Atomic commits per task:** Each task committed independently made the `fix(05-04)` patch easy to isolate and review

### What Was Inefficient
- **Two-phase dark mode debug:** The dark mode rendering issues (black text on dark background, white window body in dark mode) required a separate fix plan (05-04) after the main wiring was done — could have been caught earlier if a dark mode visual check was part of 05-03 verification
- **WPF ThemeMode=System caveat discovery late:** The experimental ThemeMode API does not darken custom ResourceDictionary colors — this required an extra fix pass; worth noting in phase planning for future theming work
- **MILESTONES.md accomplishments missing at archival:** The `gsd-tools milestone complete` command wrote "(none recorded)" because SUMMARY files don't have a structured `one_liner` field — accomplishments had to be backfilled manually

### Patterns Established
- **PreviewKeyDown in code-behind:** WPF TreeView keyboard customization is best done in code-behind with `PreviewKeyDown` + `e.Handled=true` to prevent native tree key handling from conflicting
- **ThemeService.SwapCustomTheme() never calls Clear():** Remove only the existing Themes/ entry by URI match — calling `Clear()` destroys converter MergedDictionaries
- **NoWarn WPF0001 project-wide:** Suppress the ThemeMode experimental warning in `.csproj` not per-file — XAML attributes can't use C# `#pragma`
- **LocalApplicationData for settings.json:** Use `Environment.SpecialFolder.LocalApplicationData` (not Roaming) to avoid cross-machine sync of app state

### Key Lessons
1. **Visual-only features need human verification gates** — dark mode rendering cannot be verified by build success alone; always include a human-verify step for UI appearance
2. **WPF Fluent ThemeMode only affects Fluent controls, not custom ResourceDictionary colors** — custom brushes must be explicitly bound to DynamicResource keys; ThemeMode alone is not sufficient
3. **Type-ahead needs cycling behavior by default** — the plan specified jump-to-first-match, but users expect repeated key presses to cycle through multiple matches; this was discovered during execution and added inline

### Cost Observations
- Model mix: ~100% sonnet (balanced profile)
- Sessions: ~5 focused sessions
- Notable: Phase 4 (keyboard nav) took 30 min vs Phase 5's 25 min across 4 plans — complex WPF container resolution was the main bottleneck

---

## Milestone: v1.0 — MVP

**Shipped:** 2026-02-27
**Phases:** 3 | **Plans:** 11

### What Was Built
- WPF scaffold with MVVM (CommunityToolkit.Mvvm 8.3.2), tree-view folder browser, recursive background scanner
- Hierarchical tree with column sorting, pause/resume/cancel scan control, folder size/file-count metadata
- Tri-state checkbox selection with parent/child propagation, batch delete (Recycle Bin + permanent), safety denylist

### What Worked
- **Two-pass scan (depth-3 fast + deep background):** Tree appears immediately; deep nodes fill in without blocking UI
- **Exact-path denylist (Contains, not StartsWith):** Subfolders of protected paths remain selectable — C:\Windows\Temp is not blocked
- **IProgress<T> constructed on UI thread:** Captures WPF SynchronizationContext before Task.Run; no Dispatcher.Invoke needed

### Key Lessons
1. **CommunityToolkit.Mvvm 8.3.2 is the stable pin** — 8.4.x requires LangVersion=preview; don't upgrade without testing
2. **VirtualizingStackPanel requires CanContentScroll=True** — without it, WPF virtualization does not engage for large trees
3. **SharedSizeGroup for column alignment** — the only way to align header and row columns in HierarchicalDataTemplate trees

---

## Cross-Milestone Trends

### Process Evolution

| Milestone | Phases | Plans | Key Change |
|-----------|--------|-------|------------|
| v1.0 | 3 | 11 | Initial GSD workflow — established scan/select/delete core |
| v1.1 | 2 | 5 | Keyboard + theming — smaller, tighter milestone; human-verify gates added |

### Top Lessons (Verified Across Milestones)

1. **Human verification gates catch UI-only regressions** — build success is not sufficient for visual features
2. **Atomic commits per task** make targeted fixes (like `fix(05-04)`) easy to isolate and review
3. **WPF has many non-obvious gotchas** (virtualization, SharedSizeGroup, ThemeMode scope) — plan for discovery time on new WPF subsystems
