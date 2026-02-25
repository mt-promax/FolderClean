---
phase: 01-foundation
plan: 03
subsystem: ui
tags: [wpf, dotnet9, mvvm, communitytoolkit, safety, denylist, protection, access-denied]

# Dependency graph
requires:
  - phase: 01-02
    provides: ScanService, ScanResult.DeniedPaths, _lastDeniedPaths stored in MainViewModel, Models/Services directories

provides:
  - SafetyService static class with exact-path denylist (IsProtected, FilterSafePaths, Normalize)
  - FolderNode partial ObservableObject with IsProtected, IsAccessDenied, IsSelectable, ProtectionTooltip
  - FolderNode.Create factory: evaluates SafetyService.IsProtected at construction time (SAFE-01 Layer 1)
  - FolderNode.CreateDenied factory: marks access-denied nodes for SAFE-02 visible indicator
  - MainViewModel.BuildFolderNodes: integration method combining scanned and denied paths into FolderNode list

affects: [phase-02, phase-03]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "Exact-path denylist: Contains() not StartsWith() — subfolders inside protected parent remain selectable"
    - "Two-layer safety: Layer 1 at FolderNode.Create (selection time); Layer 2 via FilterSafePaths in Phase 3 delete executor"
    - "Denylist initialized via Environment.GetFolderPath at class load — handles non-default drives and localized Windows"
    - "AppData parent protected by walking up one level from SpecialFolder.ApplicationData via Directory.GetParent"
    - "ObservableProperty with [NotifyPropertyChangedFor] on source fields to propagate IsSelectable and ProtectionTooltip changes"

key-files:
  created:
    - FolderClean/Services/SafetyService.cs
    - FolderClean/Models/FolderNode.cs
  modified:
    - FolderClean/ViewModels/MainViewModel.cs

key-decisions:
  - "Exact-path equality (Contains) not prefix matching (StartsWith) — C:\\Windows protected; C:\\Windows\\System32 is not"
  - "Denylist resolved at static class initialization — no per-call overhead, works regardless of drive letter"
  - "AppData parent (C:\\Users\\[user]\\AppData) protected by walking up from SpecialFolder.ApplicationData"
  - "Hardcoded C:\\ fallbacks added for server SKUs where SpecialFolder returns empty string"
  - "BuildFolderNodes is internal static — directly testable without instantiating MainViewModel"

patterns-established:
  - "Safety Layer 1 pattern: FolderNode.Create calls SafetyService.IsProtected at construction; protection is immutable thereafter"
  - "Factory method pattern: Create() and CreateDenied() enforce correct initialization; no public constructors needed"
  - "ProtectionTooltip pattern: empty string when selectable — XAML ToolTipService.ToolTip binding shows nothing when empty"

requirements-completed: [SAFE-01, SAFE-02]

# Metrics
duration: 3min
completed: 2026-02-25
---

# Phase 1 Plan 03: Safety Service and FolderNode Model Summary

**Two-layer system folder protection via exact-path SafetyService denylist wired into FolderNode at construction time, with access-denied visibility for SAFE-01 and SAFE-02 compliance**

## Performance

- **Duration:** 3 min
- **Started:** 2026-02-25T00:33:46Z
- **Completed:** 2026-02-25T00:37:20Z
- **Tasks:** 3
- **Files modified:** 3

## Accomplishments
- SafetyService.IsProtected uses exact-path HashSet Contains (OrdinalIgnoreCase) — not prefix matching — enforcing CONTEXT.md rule that only the parent folder is protected, not its subtree
- FolderNode.Create fires SafetyService.IsProtected at construction (SAFE-01 Layer 1): once a node is created protected, that state is immutable
- FolderNode.CreateDenied builds access-denied nodes from ScanResult.DeniedPaths for SAFE-02 visible warning in tree view
- IsSelectable computed property — binds checkbox IsEnabled in Phase 3 — derives from both IsProtected and IsAccessDenied
- ProtectionTooltip switch expression returns exact error text per CONTEXT.md spec or empty string for selectable nodes
- BuildFolderNodes integration method added to MainViewModel: combines scanned paths and denied paths into ordered FolderNode list
- FilterSafePaths pre-deletion guard method available for Phase 3 delete executor (Layer 2 check)
- All three Phase 1 plans (01-01, 01-02, 01-03) build together with zero errors and zero warnings

## Task Commits

Each task was committed atomically:

1. **Task 1: Create SafetyService with exact-path denylist** - `db536fc` (feat)
2. **Task 2: Create FolderNode model with IsProtected, IsAccessDenied, and factory methods** - `72b1384` (feat)
3. **Task 3: Add BuildFolderNodes integration method to MainViewModel** - `3dac311` (feat)

**Plan metadata:** _(docs commit pending)_

## Files Created/Modified
- `FolderClean/Services/SafetyService.cs` - Static class: BuildDenylist, IsProtected (exact-path), FilterSafePaths (Layer 2), Normalize
- `FolderClean/Models/FolderNode.cs` - ObservableObject partial class: Path, DisplayName, SizeBytes, SizeDisplay, IsProtected, IsAccessDenied, IsSelectable, ProtectionTooltip, Create, CreateDenied, FormatSize
- `FolderClean/ViewModels/MainViewModel.cs` - Added BuildFolderNodes(scannedPaths, deniedPaths) internal static method

## Decisions Made
- Exact-path equality (not prefix match): `ProtectedPaths.Contains(normalized)` enforces the CONTEXT.md locked decision that "protection applies to the parent folder only — subfolders inside a protected parent are still selectable"
- Denylist resolved at static class initialization via Environment.GetFolderPath — no per-call overhead and handles non-C: drive letters, localized Windows SKUs
- AppData parent protected by walking up from SpecialFolder.ApplicationData via Directory.GetParent — CONTEXT.md requires protecting "AppData" (parent), not just Roaming
- Hardcoded C: fallbacks (C:\Windows, C:\Program Files, C:\Program Files (x86)) guard against server SKUs where SpecialFolder returns empty string
- BuildFolderNodes is internal static — allows Phase 2 and Phase 3 to call it without ViewModel instantiation; simplifies testing

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] Removed invalid `[NotifyPropertyChangedFor(nameof(SizeDisplay))]` self-reference on `_sizeDisplay`**
- **Found during:** Task 2 (FolderNode model creation)
- **Issue:** The plan code placed `[NotifyPropertyChangedFor(nameof(SizeDisplay))]` on the `_sizeDisplay` field, but MVVMTK0015 error fires when the target of `[NotifyPropertyChangedFor]` is the same property that `[ObservableProperty]` already generates — self-referencing is invalid. The source generator already notifies `SizeDisplay` when `_sizeDisplay` changes; the extra attribute was redundant and illegal.
- **Fix:** Removed the `[NotifyPropertyChangedFor(nameof(SizeDisplay))]` attribute from `_sizeDisplay`
- **Files modified:** FolderClean/Models/FolderNode.cs
- **Verification:** dotnet build exits 0, 0 errors, 0 warnings after removal
- **Committed in:** `72b1384` (Task 2 commit)

---

**Total deviations:** 1 auto-fixed (1 bug)
**Impact on plan:** Required fix for build correctness — MVVMTK0015 is a compile-time error from CommunityToolkit.Mvvm source generator. No scope creep.

## Issues Encountered
None beyond the auto-fixed MVVMTK0015 compiler error documented above.

## User Setup Required
None - no external service configuration required.

## Next Phase Readiness
- SafetyService is fully operational: Phase 3 delete executor can call FilterSafePaths before any deletion
- FolderNode model is ready for Phase 2 tree view binding: Children collection and tri-state IsChecked will be added in subsequent phases
- BuildFolderNodes integration point is established: Phase 2 wires this into TreeView ItemsSource after scan completion
- _lastDeniedPaths from MainViewModel feeds directly into BuildFolderNodes deniedPaths parameter
- No blockers for Phase 2

---
*Phase: 01-foundation*
*Completed: 2026-02-25*

## Self-Check: PASSED

All 4 files verified present. All 3 task commits verified in git log.
