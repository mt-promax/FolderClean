---
phase: 05-theming-and-session
plan: 01
subsystem: ui
tags: [wpf, theming, dark-mode, settings, json, registry, resourcedictionary]

# Dependency graph
requires:
  - phase: 01-foundation
    provides: WPF project scaffold, App.xaml with converters
provides:
  - AppSettings model with ThemePreference enum and LastPath property
  - SettingsService.Load/Save via System.Text.Json to LocalApplicationData/FolderClean/settings.json
  - ThemeService.Apply() setting WPF .NET 9 ThemeMode and swapping Themes/*.xaml ResourceDictionary
  - Themes/Light.xaml with 10 named SolidColorBrush color token keys
  - Themes/Dark.xaml with matching 10 keys and dark-mode contrast values
affects: [05-02, 05-03]

# Tech tracking
tech-stack:
  added:
    - System.Text.Json (built-in .NET 9) for settings persistence
    - WPF .NET 9 ThemeMode API (experimental runtime, production XAML)
    - Microsoft.Win32.Registry for system dark mode detection
  patterns:
    - Targeted ResourceDictionary swap by URI — never call MergedDictionaries.Clear()
    - Settings DTO + static service pattern using LocalApplicationData
    - "#pragma WPF0001 disable/restore wrapping experimental ThemeMode runtime API calls"

key-files:
  created:
    - FolderClean/Models/AppSettings.cs
    - FolderClean/Services/SettingsService.cs
    - FolderClean/Services/ThemeService.cs
    - FolderClean/Themes/Light.xaml
    - FolderClean/Themes/Dark.xaml
  modified: []

key-decisions:
  - "Use LocalApplicationData (not Roaming AppData) for settings.json to avoid cross-machine sync issues"
  - "ThemeService.SwapCustomTheme() removes existing Themes/ entry by URI match rather than calling Clear() — preserves converter MergedDictionaries"
  - "ThemeMode runtime API marked [Experimental] in .NET 9 — suppress WPF0001 at usage site with pragma"
  - "IsSystemDarkMode() reads Windows registry AppsUseLightTheme key (0=dark, >0=light)"

patterns-established:
  - "Pattern: ResourceDictionary swap — FirstOrDefault by Source.OriginalString.Contains('Themes/'), Remove, then Add"
  - "Pattern: SettingsService — try/catch Load() returning new AppSettings() on any failure"
  - "Pattern: ThemeService.Apply(ThemePreference) as single entry point for all theme changes"

requirements-completed: [THEME-01, THEME-02, THEME-03, SESS-01, SESS-02]

# Metrics
duration: 2min
completed: 2026-02-28
---

# Phase 5 Plan 01: Theming & Session Foundation Summary

**AppSettings/SettingsService for JSON persistence to LocalApplicationData, ThemeService with WPF .NET 9 ThemeMode + targeted ResourceDictionary swap, and 10-key Light/Dark color token ResourceDictionaries**

## Performance

- **Duration:** 2 min
- **Started:** 2026-02-28T14:18:36Z
- **Completed:** 2026-02-28T14:20:46Z
- **Tasks:** 2
- **Files modified:** 5 (all created)

## Accomplishments

- AppSettings sealed class with ThemePreference enum (System/Light/Dark) and LastPath property for session persistence
- SettingsService.Load() with graceful fallback on missing/corrupt file; Save() with auto-directory creation
- ThemeService.Apply() integrating WPF .NET 9 ThemeMode with targeted custom ResourceDictionary swap (never calls Clear())
- Light.xaml and Dark.xaml each defining 10 semantic SolidColorBrush color token keys for all custom colors in MainWindow

## Task Commits

Each task was committed atomically:

1. **Task 1: Create AppSettings model, SettingsService, and ThemePreference enum** - `fa4bf7e` (feat)
2. **Task 2: Create ThemeService and Light/Dark ResourceDictionaries** - `dc1f3c8` (feat)

## Files Created/Modified

- `FolderClean/Models/AppSettings.cs` - ThemePreference enum + AppSettings DTO (ThemePreference, LastPath)
- `FolderClean/Services/SettingsService.cs` - Static Load/Save using System.Text.Json to LocalApplicationData/FolderClean/settings.json
- `FolderClean/Services/ThemeService.cs` - Apply() sets ThemeMode + swaps Themes/*.xaml; IsSystemDarkMode() reads registry
- `FolderClean/Themes/Light.xaml` - Light palette ResourceDictionary with 10 named SolidColorBrush keys
- `FolderClean/Themes/Dark.xaml` - Dark palette ResourceDictionary with 10 matching keys and dark-mode contrast values

## Decisions Made

- **LocalApplicationData over Roaming:** Prevents cross-machine sync issues where saved paths on machine A don't exist on machine B
- **Targeted ResourceDictionary removal by URI:** `FirstOrDefault(d => d.Source?.OriginalString?.Contains("Themes/"))` ensures converter MergedDictionaries are never disturbed
- **#pragma WPF0001 at usage site:** Scoped suppression (not project-wide NoWarn) makes the experimental API boundary explicit
- **IsSystemDarkMode() via registry:** Direct registry read of `AppsUseLightTheme` is reliable fallback independent of ThemeMode API

## Deviations from Plan

None - plan executed exactly as written.

## Issues Encountered

None.

## User Setup Required

None - no external service configuration required.

## Next Phase Readiness

Foundation layer complete. Plans 02 and 03 can proceed:
- Plan 02: Wire App.xaml.cs OnStartup/OnExit, update App.xaml with ThemeMode="System" + Light.xaml merged, add CycleTheme command to MainViewModel
- Plan 03: Replace hardcoded hex colors in MainWindow.xaml with DynamicResource color token keys

All 5 color token contracts (ToolbarBackgroundBrush, SeparatorBorderBrush, SelectionBarBackgroundBrush, SelectionBarBorderBrush, SelectionBarForegroundBrush, ColumnHeaderBackgroundBrush, EmptyStateForegroundBrush, ExpandArrowForegroundBrush, DisabledForegroundBrush, HoverBackgroundBrush) are established in both theme files.

---
*Phase: 05-theming-and-session*
*Completed: 2026-02-28*
