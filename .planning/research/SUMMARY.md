# Project Research Summary

**Project:** FolderClean — Windows Desktop Folder Cleanup Tool
**Domain:** Windows desktop file manager / batch folder deletion utility
**Researched:** 2026-02-24
**Confidence:** MEDIUM (stack research has a critical unresolved conflict; all other areas HIGH)

## Executive Summary

FolderClean is a Windows-only folder cleanup utility focused on a single, high-value workflow: browse a folder tree, select folders by checkbox, and batch-delete them — either to the Recycle Bin (safe) or permanently (confirmed). The domain is well-understood; mature comparators (WizTree, WinDirStat, TreeSize) provide a clear table-stakes baseline. The core engineering challenges are not novel: lazy-loaded tree views over large file systems, background size calculation without UI freezing, safe batch deletion with per-folder error handling, and protection against accidental deletion of system directories. All of these have well-documented solutions.

**Critical unresolved conflict:** The two technology research threads produced incompatible recommendations. STACK.md recommends Tauri 2 + React + TypeScript + Rust (small binary, modern web UI, Rust for file I/O). ARCHITECTURE.md describes a WPF + MVVM + C# architecture (.NET 6+, XAML views, System.IO, IProgress<T>). Both are viable; they differ in team familiarity, binary size, UI toolkit maturity, and how deeply Windows-native the shell integration needs to be. This conflict must be resolved before any implementation begins — the architecture, component boundaries, and build system are completely different depending on which path is chosen. See the Gaps section below for the decision criteria.

The key risks are data loss (deleting system folders or misreporting Recycle Bin success), UI freezing on large directory scans, and incorrect folder size reporting. Each of these has a clear prevention strategy identified in research. The app should be built with a safety-first mindset: two-layer denylist checks on protected paths, async I/O everywhere, per-folder error accumulation (never abort-on-first-error), and Recycle Bin verification. These guardrails must be established in the foundational phase before any UI is wired to live file system operations.

## Key Findings

### Recommended Stack

Two viable stacks emerged from research. The team must choose one before planning begins.

**Option A — Tauri 2 + React + TypeScript + Rust (STACK.md recommendation)**

Tauri 2 ships a 3–8 MB installer by using the system WebView2 (Edge) instead of bundling Chromium. The Rust backend handles file system operations directly via the `trash` crate (Recycle Bin), `walkdir` + `rayon` (parallel directory scanning), and `tokio` (async IPC). The frontend is React 18 + TypeScript + MUI, with `@mui/x-tree-view` `RichTreeView` providing production-ready checkbox tree view with multi-select and virtual scrolling. This option is appropriate if installer size and a modern UI are priorities, and if the team can write Rust.

**Option B — WPF + MVVM + C# / .NET 6+ (ARCHITECTURE.md assumption)**

WPF is the most mature Windows-native framework for this kind of utility. The MVVM pattern (INotifyPropertyChanged, ObservableCollection, ICommand) is extremely well-documented. System.IO, `Directory.Delete`, `IProgress<T>`, and the VB FileSystem Recycle Bin wrapper are all stable, high-confidence APIs. WPF TreeView with UI virtualization enabled handles large trees well. This option is appropriate if the team knows C# and values stability and native Windows look-and-feel over installer size.

**Core technologies (Option A — if Tauri chosen):**
- Tauri 2.x: Desktop shell + IPC bridge — eliminates Electron's 150–200 MB overhead
- Rust 1.75+: Backend file I/O — `trash` crate for Recycle Bin, `walkdir` + `rayon` for parallel scanning
- React 18 + TypeScript 5: UI — `@mui/x-tree-view` RichTreeView with checkbox multi-select
- Vite 5: Build tool — Tauri's default, fast HMR
- tokio 1.x: Async runtime — prevents UI freeze during long scans
- serde / serde_json: IPC serialization — required for Tauri command payloads

**Core technologies (Option B — if WPF chosen):**
- .NET 6+ / C#: Runtime — System.IO, async/await, IProgress<T>
- WPF + XAML: UI layer — MVVM with INotifyPropertyChanged, ObservableCollection
- Microsoft.VisualBasic.FileIO: Recycle Bin — `RecycleOption.SendToRecycleBin` wrapper
- Shell32 SHFileOperation / IFileOperation COM: Alternative Recycle Bin API for edge cases

See `STACK.md` for full alternatives analysis and version requirements.

### Expected Features

The feature set is well-defined by competitive analysis of WinDirStat, WizTree, TreeSize, SpaceSniffer, and Files app. Confidence is HIGH for table stakes.

**Must have (table stakes):**
- Collapsible lazy-loaded folder tree — primary navigation; without it the app does not exist
- Folder size + file count per node — core value proposition; enables informed delete decisions
- Multi-select via tri-state checkboxes with parent/child propagation — the point of a batch tool
- Batch delete with Recycle Bin option — primary action; Recycle Bin is non-negotiable for user trust
- Permanent delete option with mandatory safety confirmation dialog — shows folder list + total size
- Progress indicators for both scan and delete — absence makes app appear frozen
- Permission / access error handling with visible feedback — first run on any real machine hits this

**Should have (v1 differentiators, high value / low effort):**
- Scan a specific subtree (folder picker) — avoids full-drive scan for focused cleanup
- Sort folders by size largest-first — single sort pass, immediate usability gain
- Real-time progressive size updates during scan — feels fast and modern vs. wait-for-full-scan
- Selected-total summary bar (footer) — live count + GB to free; zero implementation risk

**Defer to v2:**
- Excluded paths / pattern filter (skip node_modules, .git) — useful for developers, needs settings UI
- Dark mode — cosmetic; add after core flow is stable
- Keyboard shortcuts — polish pass after tree interaction is solid
- Undo (Recycle Bin restore) — adds implementation complexity for an edge-case recovery path

**Hard anti-features (never build):**
- File-level selection, scheduled deletion, duplicate finder, registry cleaner, network drives, cloud storage

See `FEATURES.md` for full feature dependency graph and competitive rationale.

### Architecture Approach

Note: The architecture described below maps to the WPF/MVVM path (Option B). If Tauri is chosen, the layer names change (Rust commands replace services, React components replace XAML views, Tauri IPC replaces data binding) but the conceptual separation of concerns is identical and the build order remains the same.

FolderClean uses a strict layered architecture: a pure presentation layer (no business logic in views), a ViewModel/application-services layer that orchestrates state, and platform-service wrappers that isolate all OS API calls. This separation enables each layer to be built and tested independently.

**Major components:**
1. UI Layer (XAML views / React components) — renders tree, toolbar, summary dialog; zero business logic
2. MainViewModel / App State — orchestrates root path, tree population, delete mode, triggers deletion flow
3. FolderNodeViewModel / Tree Node State — single folder: name, path, size, file count, tri-state checkbox, lazy children
4. FileSystemService — wraps OS directory enumeration; handles access-denied per-entry; pure platform wrapper
5. SizeScannerService — async background size calculation; pushes results to nodes via IProgress<T> / Tauri events
6. DeletionService — executes batch deletion; branches on Recycle Bin vs. permanent; returns per-folder result objects; never aborts on first error
7. SummaryDialog — confirmation modal shown only before permanent delete; shows path list + total size

**Component build order (dependency-driven, applies regardless of framework):**
1. Domain models (FolderNode, DeletionResult, DeletionMode enum)
2. FileSystemService (pure OS wrapper, testable in isolation)
3. SizeScannerService (depends on FileSystemService)
4. DeletionService (depends on domain models + OS APIs)
5. FolderNodeViewModel (depends on services)
6. MainViewModel (depends on all ViewModels + services)
7. UI Views (depends on all ViewModels — purely declarative)
8. App entry / DI composition root

See `ARCHITECTURE.md` for full data flow diagrams, code patterns, and anti-patterns with code examples.

### Critical Pitfalls

Six critical pitfalls were identified (data loss or crash-level severity). All have clear prevention strategies.

1. **Accidental deletion of protected system folders** — maintain a two-layer hard-coded denylist (C:\Windows, %ProgramFiles%, drive roots, user profile root, etc.); check at selection time AND again immediately before deletion executes; never rely on a single guard
2. **UI thread freezing during large directory scans** — all file I/O (enumeration, size calculation, deletion) must run on background threads from day one; establish the async pattern in the foundational phase before wiring real data
3. **Incorrect folder size calculations** — detect and skip reparse points (junctions, symlinks) to prevent double-counting and infinite loops; surface inaccessible files as "(X files inaccessible)" rather than silently skipping; decide upfront whether to display logical size or size-on-disk and be consistent
4. **Recycle Bin API silent failures** — on network drives or exFAT volumes, SHFileOperation permanently deletes without error; verify post-operation that original path no longer exists AND Recycle Bin count increased; check drive capability before attempting recycling
5. **Windows long path (MAX_PATH) failures** — enable `<longPathAware>true</longPathAware>` in app manifest on day one; use `\\?\` prefix for all low-level Win32 calls; use `EnumerateFiles` with per-entry error handling, not `GetFiles` which throws at the first long path
6. **Permission errors aborting entire batch** — wrap each individual delete in its own try/catch; accumulate all failures into a post-operation report; never use a single try/catch around the entire batch loop

Additional moderate pitfalls: ancestor/descendant selection conflicts (normalize selection list, remove descendants before executing), confirmation dialog bypass via double-click (button de-bounce + modal blocking), tree view performance collapse on wide directories (virtual/lazy loading only).

See `PITFALLS.md` for phase-specific warning table and full prevention details.

## Implications for Roadmap

Based on research, the following phase structure is recommended. Phase ordering is driven by the dependency graph in ARCHITECTURE.md and the pitfall phase-mapping table in PITFALLS.md: safety infrastructure and async foundations must come before any UI is wired to live file system operations.

### Phase 0: Stack Decision + Project Scaffolding
**Rationale:** The Tauri/WPF conflict must be resolved before any code is written. Scaffolding includes the long-path manifest entry (Pitfall 5), which must be established on day one — retroactively enabling it causes subtle behavior changes. This is not a "feature" phase but a prerequisite gate.
**Delivers:** Resolved technology choice; working project scaffold with correct app manifest; confirmed that a test build produces the expected installer size and that the chosen tree-view component (MUI RichTreeView or WPF TreeView) renders a static mock tree
**Avoids:** Stack thrash mid-project; long-path failures discovered late; installer size surprises

### Phase 1: Core Infrastructure — Async File System + Safety Layer
**Rationale:** The deletion safety denylist and async I/O architecture must be built before any deletion capability is exposed. PITFALLS.md is explicit: "before any UI is wired to real deletion." This phase has no user-visible output but prevents all data-loss pitfalls.
**Delivers:** FileSystemService (directory enumeration with per-entry access-denied handling), SizeScannerService (async background, IProgress<T> / Tauri events), DeletionService with two-layer protected-path denylist, per-folder DeletionResult model, long-path aware file enumeration
**Addresses:** Pitfalls 1, 2, 3, 5, 6
**Research flag:** SKIP — well-documented patterns (System.IO / walkdir); no external APIs

### Phase 2: Tree View + Navigation
**Rationale:** The tree view is the primary UX surface. It must be built on top of the FileSystemService from Phase 1 to be wired to real data. Lazy loading and UI virtualization must be implemented here, not retrofitted. Size display connects back to SizeScannerService.
**Delivers:** Collapsible lazy-loaded folder tree starting from drive roots or user-chosen root (folder picker); real-time progressive size + file count per node as background scan completes; sort by size; progress indicator during scan; inaccessible nodes visually flagged
**Implements:** FolderNodeViewModel (lazy load, tri-state checkbox, INotifyPropertyChanged), FileSystemService integration, folder-picker dialog
**Avoids:** Pitfall 9 (tree performance collapse — virtual loading from the start)
**Research flag:** SKIP — lazy-load tree with placeholder children is a well-established pattern; MUI RichTreeView / WPF TreeView documentation is comprehensive

### Phase 3: Multi-Select + Selection State
**Rationale:** Checkbox selection with tri-state propagation is architecturally independent from tree rendering but depends on the tree nodes existing. It's logically separate because the propagation state machine is non-trivial and needs its own testing pass before deletion is wired to it.
**Delivers:** Checkbox multi-select with tri-state parent/child propagation; ancestor/descendant conflict normalization (Pitfall 8); live selected-total summary bar showing count + GB to free
**Implements:** IsChecked propagation logic on FolderNodeViewModel, MainViewModel.SelectedFolders computed property
**Avoids:** Pitfall 8 (selection conflicts causing double-delete errors)
**Research flag:** SKIP — tri-state checkbox propagation is a known pattern with code examples in ARCHITECTURE.md

### Phase 4: Deletion Engine + Safety UI
**Rationale:** Deletion is the highest-risk phase. It must be built last among core features, after the safety infrastructure (Phase 1), the selection model (Phase 3), and the tree (Phase 2) are all solid. The confirmation dialog, Recycle Bin verification, and per-folder error reporting are all part of this phase.
**Delivers:** Batch delete to Recycle Bin (no confirmation, recoverable); batch permanent delete (mandatory confirmation dialog with path list + total size); post-deletion per-folder result display (deleted / failed-access-denied / failed-in-use / skipped); Recycle Bin drive capability pre-check; post-Recycle Bin verification; button de-bounce on confirmation dialog
**Implements:** DeletionService integration into MainViewModel, SummaryDialog, delete commands
**Avoids:** Pitfalls 1, 4, 6, 7, 10
**Research flag:** NEEDS RESEARCH — Recycle Bin API behavior on edge cases (exFAT drives, long paths, network paths) should be spiked early in this phase; verify `trash` crate (Tauri path) or `IFileOperation` COM (WPF path) handles these cases before committing to the API

### Phase 5: Polish + Error Reporting
**Rationale:** After the core happy path is working end-to-end, a dedicated phase for error visibility, edge cases, and UX polish prevents these from being perpetually deferred.
**Delivers:** Per-folder error report screen after batch operations; lock icon / "(Access Denied)" visual on inaccessible tree nodes; progress bar weighted by bytes (not folder count); drive enumeration latency fix (async, skip empty optical drives); case-insensitive path comparison audit; trailing-slash normalization audit
**Avoids:** Pitfalls 11, 12, 13, 14
**Research flag:** SKIP — minor pitfalls with clear fixes; no external APIs

### Phase 6: Developer Features (v1.1 candidate)
**Rationale:** Excluded paths / pattern filter and dark mode are explicitly deferred to post-core in FEATURES.md. They add meaningful value for developer users but require a settings UI that shouldn't block the core tool launch.
**Delivers:** Configurable excluded-paths pattern list (skip node_modules, .git, build/ during scan); settings persistence; dark mode; keyboard shortcuts (Delete, Space to toggle, arrow navigation)
**Research flag:** SKIP — standard settings/persistence patterns; no novel technology

### Phase Ordering Rationale

- Phases 1 and 2 must precede Phase 4: deletion can only be safely exposed after the safety layer and tree are solid
- Phase 3 (selection) must precede Phase 4 (deletion): the deletion engine operates on the selection state
- Phase 0 is a prerequisite gate, not a feature phase — do not skip it
- The ARCHITECTURE.md component build order (models → services → viewmodels → views) maps directly onto Phases 1 → 2 → 3 → 4
- Phase 6 is explicitly v1.1 scope based on FEATURES.md anti-feature analysis

### Research Flags

Phases needing deeper research during planning:
- **Phase 0:** Resolve the Tauri vs. WPF stack conflict — requires a team decision and a one-day spike to verify the chosen tree-view component handles the required checkbox + virtual scroll interaction before committing
- **Phase 4:** Recycle Bin API edge cases — spike `trash` crate (Tauri) or `IFileOperation` COM (WPF) against an exFAT drive, a path >260 characters, and a locked file before building the full deletion UI

Phases with standard, well-documented patterns (skip research-phase):
- **Phase 1:** System.IO / walkdir async patterns are extensively documented
- **Phase 2:** Lazy-load tree with placeholder children is a canonical pattern; MUI and WPF docs are comprehensive
- **Phase 3:** Tri-state checkbox propagation has code examples in ARCHITECTURE.md
- **Phase 5:** Minor pitfall fixes, no external APIs
- **Phase 6:** Standard settings persistence, no novel technology

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Stack | MEDIUM | Critical unresolved conflict between Tauri 2 (STACK.md) and WPF/C# (ARCHITECTURE.md); both are individually sound; must be resolved in Phase 0 |
| Features | HIGH | Based on direct analysis of 7 comparable tools; table stakes are universal; differentiator list is well-reasoned gap analysis |
| Architecture | HIGH | WPF MVVM patterns are extremely well-documented; conceptual layer separation applies equally to Tauri path; component build order is dependency-driven and unambiguous |
| Pitfalls | HIGH | Well-documented Windows system programming failure modes; all 6 critical pitfalls have specific, actionable prevention strategies with detection signals |

**Overall confidence:** MEDIUM (driven by the unresolved stack conflict; everything else is HIGH)

### Gaps to Address

- **Stack conflict (Tauri vs. WPF):** The single highest-priority decision before roadmap phase planning begins. Decision criteria: (1) Does the team have Rust experience? (2) Is installer size a hard constraint? (3) Is native Windows look-and-feel a hard requirement? Tauri wins on size; WPF wins on native feel and .NET ecosystem familiarity. Run a one-day spike with each option's tree-view component before deciding.
- **MUI RichTreeView lazy-load API surface:** STACK.md flags this as MEDIUM confidence — the async loading API was evolving in 2024/2025. Verify current `experimentalFeatures={{ indeterminateCheckboxes: true }}` and controlled lazy-load patterns against the live MUI X docs before committing to this component (only relevant if Tauri path is chosen).
- **`trash` crate Windows edge cases:** STACK.md flags as MEDIUM confidence. Spike against UNC paths, paths >260 characters, and exFAT drives before Phase 4 (only relevant if Tauri path is chosen).
- **Tauri 2 actual installer size:** STACK.md notes the 3–8 MB figure should be verified with a test build since the WebView2 bootstrapper adds complexity.

## Sources

### Primary (HIGH confidence)
- Microsoft Docs: SHFileOperationW — https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shfileoperationw
- Microsoft Docs: IFileOperation COM — https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-ifileoperation
- Microsoft Docs: Maximum Path Length Limitation — https://learn.microsoft.com/en-us/windows/win32/fileio/maximum-file-path-limitation
- Microsoft Docs: Long Paths in .NET — https://learn.microsoft.com/en-us/dotnet/standard/io/file-path-formats#long-paths
- Microsoft Docs: SHQueryRecycleBin — https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shqueryrecyclebina
- Microsoft Docs: WPF TreeView — https://docs.microsoft.com/en-us/dotnet/desktop/wpf/controls/treeview
- Microsoft Docs: System.IO Namespace — https://docs.microsoft.com/en-us/dotnet/api/system.io
- Microsoft Docs: IProgress<T> / TAP pattern — https://docs.microsoft.com/en-us/dotnet/standard/asynchronous-programming-patterns/task-based-asynchronous-pattern-tap
- Tauri 2.0 release announcement — https://tauri.app/blog/tauri-2-0-0-released/
- MUI X Tree View docs — https://mui.com/x/react-tree-view/

### Secondary (MEDIUM confidence)
- `trash` crate (v3.x) — https://crates.io/crates/trash — Recycle Bin wrapper for Rust; Windows edge cases unverified
- `walkdir` crate (v2.x) — https://crates.io/crates/walkdir — recursive directory traversal
- MUI X Tree View lazy-load API — https://mui.com/x/react-tree-view/ — API was evolving in 2024/2025; verify before use
- Tauri 2 installer size claim (3–8 MB) — verify with test build

### Tertiary (comparative analysis)
- Direct product analysis: WinDirStat, WizTree 4.x, TreeSize Free/Pro, SpaceSniffer, Files app v3, Directory Opus 13, CCleaner — feature table stakes baseline

---
*Research completed: 2026-02-24*
*Ready for roadmap: yes — pending Phase 0 stack decision*
