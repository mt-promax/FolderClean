# Milestones

## v1.1 Polish & UX (Shipped: 2026-03-01)

**Stats:** 2 phases, 5 plans, 25 commits, 28 files changed (~3,600 net LOC)
**Timeline:** 2026-02-28 → 2026-03-01 (3 days)

**Key accomplishments:**
- Full keyboard navigation: arrows, Space (checkbox toggle), Delete (Recycle Bin), Shift+Delete (permanent), type-ahead cycling through siblings
- AppSettings + SettingsService + ThemeService foundation with Light/Dark ResourceDictionaries (10 semantic color tokens each)
- WPF ThemeMode=System integration; all hardcoded hex colors replaced with DynamicResource references across MainWindow.xaml
- Full lifecycle wiring: OnStartup applies saved theme before window renders, auto-scans remembered path via Dispatcher.BeginInvoke; OnExit saves both settings
- CycleThemeCommand (System→Light→Dark→System) with immediate UI redraw and persistence on every toggle
- Dark mode completeness fix: window/tree backgrounds and column header foregrounds explicitly bound to theme brushes

---

## v1.0 MVP (Shipped: 2026-02-28)

**Phases completed:** 3 phases, 11 plans, 3 tasks

**Key accomplishments:**
- (none recorded)

---

