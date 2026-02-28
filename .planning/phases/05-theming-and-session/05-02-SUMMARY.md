---
phase: 05-theming-and-session
plan: 02
subsystem: ui
tags: [wpf, theming, xaml, dynamicresource, fluent, thememode]

# Dependency graph
requires:
  - phase: 05-01
    provides: Light.xaml and Dark.xaml color token ResourceDictionaries (10 named SolidColorBrush keys)
provides:
  - App.xaml with ThemeMode="System" on Application element and Themes/Light.xaml merged at startup
  - FolderClean.csproj with WPF0001 suppressed project-wide via NoWarn
  - MainWindow.xaml with all 10 hardcoded hex color values replaced by DynamicResource keys
affects: [05-03]

# Tech tracking
tech-stack:
  added: []
  patterns:
    - "DynamicResource (not StaticResource) for all theme-sensitive colors — enables runtime swap without rebinding"
    - "ResourceDictionary.MergedDictionaries wrapping inline Application.Resources — required structure when mixing merged dicts and inline converters"
    - "ThemeMode='System' as XAML attribute on Application element (no pragma needed at XAML level)"

key-files:
  created: []
  modified:
    - FolderClean/App.xaml
    - FolderClean/FolderClean.csproj
    - FolderClean/MainWindow.xaml

key-decisions:
  - "NoWarn WPF0001 project-wide (not per-file pragma) since ThemeService already has per-file pragma — project-wide suppression handles XAML-level ThemeMode attribute which cannot use pragma"
  - "Inline converters (BoolToVisibility, InverseBoolToVisibility, ColNameMinWidth) preserved outside MergedDictionaries block within the same ResourceDictionary root"

patterns-established:
  - "Pattern: Wrap Application.Resources in <ResourceDictionary> with <ResourceDictionary.MergedDictionaries> when adding merged dicts alongside existing inline resources"

requirements-completed: [THEME-01, THEME-02]

# Metrics
duration: 3min
completed: 2026-02-28
---

# Phase 5 Plan 02: XAML Theming Wiring Summary

**ThemeMode=System on App.xaml, WPF0001 suppressed project-wide, and all 10 hardcoded hex colors in MainWindow.xaml replaced with DynamicResource keys backed by Themes/Light.xaml and Themes/Dark.xaml**

## Performance

- **Duration:** 3 min
- **Started:** 2026-02-28T14:23:09Z
- **Completed:** 2026-02-28T14:26:00Z
- **Tasks:** 2
- **Files modified:** 3

## Accomplishments

- App.xaml updated with ThemeMode="System" attribute enabling WPF Fluent built-in controls to respond to system theme
- App.xaml restructured to wrap Application.Resources in a ResourceDictionary with MergedDictionaries merging Themes/Light.xaml as startup dictionary — inline converters preserved
- FolderClean.csproj gains NoWarn WPF0001 project-wide, eliminating experimental ThemeMode API warning from both ThemeService pragma usage site and the XAML attribute
- MainWindow.xaml: all 10 hardcoded hex color values replaced with DynamicResource references — zero hex color literals remain

## Task Commits

Each task was committed atomically:

1. **Task 1: Update App.xaml with ThemeMode and merge Themes/Light.xaml; suppress WPF0001 in csproj** - `f1fe98f` (feat)
2. **Task 2: Replace all hardcoded hex colors in MainWindow.xaml with DynamicResource keys** - `8f90da6` (feat)

## Files Created/Modified

- `FolderClean/App.xaml` - Added ThemeMode="System", wrapped resources in ResourceDictionary with MergedDictionaries merging Themes/Light.xaml, preserved inline converters
- `FolderClean/FolderClean.csproj` - Added `<NoWarn>$(NoWarn);WPF0001</NoWarn>` to PropertyGroup
- `FolderClean/MainWindow.xaml` - Replaced all 10 hex colors: ToolbarBackgroundBrush, SeparatorBorderBrush (x3), SelectionBarBackgroundBrush, SelectionBarBorderBrush, SelectionBarForegroundBrush, ColumnHeaderBackgroundBrush, EmptyStateForegroundBrush, ExpandArrowForegroundBrush, HoverBackgroundBrush, DisabledForegroundBrush (x6)

## DynamicResource Replacements Applied

| Hex Value | DynamicResource Key | Location(s) |
|-----------|--------------------|-|
| #F5F5F5 | ToolbarBackgroundBrush | Row 0 toolbar Border Background |
| #DDDDDD | SeparatorBorderBrush | Row 0 toolbar Border BorderBrush, Column header borders x2 |
| #EBF3FF | SelectionBarBackgroundBrush | Row 1 selection bar Background |
| #C8D8F0 | SelectionBarBorderBrush | Row 1 selection bar BorderBrush |
| #1A5BB5 | SelectionBarForegroundBrush | Row 1 TextBlock Foreground |
| #F0F0F0 | ColumnHeaderBackgroundBrush | Row 2 column header Grid Background |
| #888888 | EmptyStateForegroundBrush | Empty state TextBlock Foreground |
| #666666 | ExpandArrowForegroundBrush | Expand arrow TextBlock Foreground |
| #E8F0FE | HoverBackgroundBrush | IsMouseOver trigger Bd Border Background |
| #AAAAAA | DisabledForegroundBrush | Lock icon inline + DataTrigger setters in 5 column TextBlocks |

## Decisions Made

- **Project-wide NoWarn over additional per-file pragmas:** The ThemeMode attribute in XAML cannot use C# `#pragma` directives, so project-wide NoWarn is the correct approach. ThemeService still retains its per-file pragma for clarity, but the csproj suppression also covers it.
- **Inline resources preserved outside MergedDictionaries:** WPF requires that inline resources and MergedDictionaries coexist inside the same `<ResourceDictionary>` wrapper — they must not be nested inside the MergedDictionaries block itself.

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None.

## User Setup Required

None.

## Next Phase Readiness

XAML layer complete. Plan 03 can proceed:
- Plan 03: Wire OnStartup/OnExit in App.xaml.cs, add CycleTheme command to MainViewModel, and add the theme toggle button to the toolbar — at which point ThemeService.Apply() will actually be called and the DynamicResource keys will respond to user-driven theme changes at runtime.

## Self-Check: PASSED

- FOUND: FolderClean/App.xaml
- FOUND: FolderClean/FolderClean.csproj
- FOUND: FolderClean/MainWindow.xaml
- FOUND: .planning/phases/05-theming-and-session/05-02-SUMMARY.md
- FOUND commit: f1fe98f (feat(05-02): add ThemeMode=System to App.xaml and suppress WPF0001 project-wide)
- FOUND commit: 8f90da6 (feat(05-02): replace all hardcoded hex colors in MainWindow.xaml with DynamicResource keys)
- Build: 0 errors, 0 warnings
- Hex color check: 0 occurrences of #[hex] in MainWindow.xaml

---
*Phase: 05-theming-and-session*
*Completed: 2026-02-28*
