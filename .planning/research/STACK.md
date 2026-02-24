# Technology Stack

**Project:** FolderClean — Windows Desktop Folder Cleanup Tool
**Researched:** 2026-02-24
**Overall Confidence:** MEDIUM (training data through August 2025; external verification unavailable in this session)

---

## Recommendation: Tauri 2 + React + TypeScript

**One-liner:** Tauri 2 delivers a small native-feeling Windows binary, React handles the tree view UI naturally, and Rust gives direct access to Windows APIs for Recycle Bin and folder scanning — all without the 200MB Electron overhead.

---

## Recommended Stack

### Core Framework

| Technology | Version | Purpose | Why |
|------------|---------|---------|-----|
| Tauri | 2.x (stable, released Oct 2024) | Desktop shell + native Windows API bridge | Ships a ~3–8 MB installer (vs ~150–200 MB Electron). Uses the system WebView2 (Edge) on Windows, so no bundled Chromium. Rust backend has direct, safe access to Windows shell APIs (SHFileOperation, IFileOperation for Recycle Bin). Tauri 2 adds mobile support but Windows-desktop support is the primary, most mature target. |
| Rust | 1.75+ (stable) | Backend logic: folder scanning, deletion, Recycle Bin | Rust's `std::fs` handles recursive size calculation well. The `windows` crate (official Microsoft-maintained) exposes Win32 COM APIs including `IFileOperation` for Recycle Bin moves. `trash` crate (v3.x) wraps Recycle Bin deletion with a clean API — no COM boilerplate needed. |
| React | 18.x | UI layer: tree view, checkboxes, confirmation dialog | The most mature ecosystem for complex interactive UIs. `@mui/x-tree-view` (MUI v6/v7) provides a production-ready tree with virtual scrolling, multi-select, and checkbox support — exactly what this app needs. Alternatives (Vue, Svelte) have thinner tree-view library ecosystems. |
| TypeScript | 5.x | Type safety across the frontend | Standard at this point. The Tauri IPC layer between frontend and Rust has official TypeScript bindings (`@tauri-apps/api`). |
| Vite | 5.x | Frontend build tool (Tauri's default) | Tauri's official scaffolding uses Vite. Fast HMR during development, tiny production bundles. No configuration needed beyond defaults. |

### UI Component Library

| Technology | Version | Purpose | Why |
|------------|---------|---------|-----|
| MUI (Material UI) | v6 or v7 | Base component system | Ships `@mui/x-tree-view` with `RichTreeView` — supports checkboxes, multi-select, lazy loading of children, and virtualization. This is the best-maintained tree-view component for React as of 2025. |
| @mui/x-tree-view | 7.x | Tree view with checkboxes | Has `multiSelect`, `checkboxSelection`, and `onItemSelectionToggle` props. Supports controlled expansion/selection state. Handles the core interaction pattern of this app. |

### Rust Backend Libraries

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| tauri | 2.x | Tauri runtime, IPC commands | Always — the core framework |
| trash | 3.x | Move to Recycle Bin | Use this over raw Win32 SHFileOperation; cross-platform if scope ever expands, and it handles Windows Recycle Bin correctly including path escaping and UNC paths |
| walkdir | 2.x | Recursive directory traversal for size calculation | Proven, fast iterator over directory trees; handles symlinks and permission errors gracefully |
| rayon | 1.x | Parallel folder size scanning | Optional but valuable: scanning large directories blocks the UI thread; rayon enables parallel traversal |
| tokio | 1.x | Async runtime for non-blocking Tauri commands | Required for any async Tauri command; prevents UI from freezing during long folder scans |
| serde / serde_json | 1.x | Serialize/deserialize data across the IPC boundary | Required by Tauri for passing structs to the frontend |
| windows | 0.58.x | Win32 API access if needed beyond `trash` | Only needed if `trash` proves insufficient for edge cases (network shares, very long paths) |

### Infrastructure / Packaging

| Technology | Version | Purpose | Why |
|------------|---------|---------|-----|
| Tauri Bundler (built-in) | 2.x | Produces .exe installer, NSIS or WiX | Built into `tauri build`; generates a proper Windows installer with code signing support |
| GitHub Actions (optional) | — | CI build for signed releases | Standard for Tauri apps; Tauri has official GitHub Actions workflows |

---

## Alternatives Considered

| Category | Recommended | Alternative | Why Not |
|----------|-------------|-------------|---------|
| Desktop shell | Tauri 2 | Electron 33 | Electron ships a full Chromium (~150–200 MB installer). This is a utility app — a 200 MB download is a mismatch. Electron's Node.js backend uses `node-gyp`-dependent native modules for Recycle Bin, which are notoriously difficult to build on Windows. Tauri's Rust backend handles this cleanly. |
| Desktop shell | Tauri 2 | WinUI 3 / Windows App SDK 1.6 | WinUI 3 is the most native-feeling option and has an excellent TreeView control. However: it requires C# or C++ (or C++/WinRT), has a steeper learning curve, packaging via MSIX is complex, and the tooling (Visual Studio, MSIX packaging) is heavyweight for a utility app. Appropriate if native Windows look/feel is a hard requirement and the team knows C#. |
| Desktop shell | Tauri 2 | .NET 9 + WPF | WPF is mature and stable but is legacy-mode Microsoft: no new major features, and TreeView requires third-party libraries (Telerik, DevExpress) for checkbox multi-select. Not the right choice for new greenfield in 2025/2026. |
| Desktop shell | Tauri 2 | Flutter for Windows | Flutter's Windows support is production-stable, but its desktop file system story is thin. No first-class Windows Recycle Bin integration, and tree view widgets are basic. Better for mobile-first apps that also need Windows. |
| UI framework | React + MUI | Vue 3 + PrimeVue | PrimeVue has a Tree component with checkbox support, but the ecosystem around it is narrower and less maintained for complex virtual-scroll scenarios. React + MUI is the more proven path for enterprise-grade tree views. |
| UI framework | React + MUI | Svelte + svelte-dnd-action | Svelte is smaller and faster, but lacks a production-grade virtualized tree view component. Would require building one from scratch — significant hidden complexity. |
| Recycle Bin API | `trash` crate | Raw Win32 SHFileOperation | Win32 SHFileOperation requires unsafe Rust and COM initialization. The `trash` crate wraps this correctly, is actively maintained, and handles Windows-specific edge cases. Only bypass it if a specific limitation is discovered. |
| Folder scanning | `walkdir` + `rayon` | `std::fs::read_dir` manually | Manual recursive read_dir is simpler but doesn't handle errors from permission-denied subdirectories gracefully and is single-threaded. `walkdir` + `rayon` is a well-known Rust pattern for this use case. |

---

## What NOT to Use

| Technology | Reason |
|------------|--------|
| Electron | 150–200 MB installer for a file utility is inappropriate. Node.js native modules for Recycle Bin are fragile on Windows. |
| WPF (.NET 9) | Legacy framework; checkbox multi-select TreeView requires expensive third-party UI libraries. Not greenfield-appropriate in 2026. |
| Qt (C++) | High complexity for a utility app; licensing costs for commercial distribution. |
| PyQt / Python + tkinter | Python packaging on Windows is messy (py2exe, PyInstaller produce large bundles). tkinter's TreeView has no checkbox support. PyQt licensing is restrictive. |
| nw.js | Effectively abandoned in favor of Electron; smaller ecosystem, same bundle-size problems. |
| WinForms (.NET 9) | The TreeView control lacks built-in checkbox + multi-select in the way this app needs. Extremely dated UI toolkit. |

---

## Installation

```bash
# Prerequisites: Rust (via rustup), Node.js 20 LTS

# Install Tauri CLI
npm install -D @tauri-apps/cli@^2

# Scaffold new project (React + TypeScript + Vite)
npm create tauri-app@latest folderclean -- --template react-ts

# Frontend dependencies
npm install @mui/material @mui/x-tree-view @emotion/react @emotion/styled

# Tauri JS API (comes with scaffold, but explicit):
npm install @tauri-apps/api@^2

# Rust backend (Cargo.toml additions):
# [dependencies]
# trash = "3"
# walkdir = "2"
# rayon = "1"
# tokio = { version = "1", features = ["full"] }
# serde = { version = "1", features = ["derive"] }
# serde_json = "1"
```

---

## Key Technical Decisions for This App

### Tree View: Lazy Loading vs. Full Load

**Decision:** Lazy-load children (expand on demand) rather than scanning the entire file system upfront.

**Rationale:** A full C:\ scan can take 30–120 seconds and produce millions of nodes. The `@mui/x-tree-view` `RichTreeView` supports async lazy loading via the `experimentalFeatures={{ indeterminateCheckboxes: true }}` flag and controlled item loading. Load child folders only when a node is expanded.

### Folder Size Calculation: On-Demand vs. Background

**Decision:** Calculate folder sizes asynchronously in the background after the tree is rendered, updating the UI progressively.

**Rationale:** Blocking UI on size calculation makes the app feel slow. Use Tauri's async commands with `tokio::spawn` so the Rust backend calculates sizes for visible/expanded nodes and emits them to the frontend via Tauri events (`tauri::AppHandle::emit`).

### Deletion: Always Confirm Permanent, Never Confirm Recycle Bin

**Decision:** Match PROJECT.md spec — summary + confirm for permanent delete, no confirm for Recycle Bin.

**Rationale:** This is the right UX. Recycle Bin is recoverable; permanent is not. The confirmation dialog should show a scrollable list of selected paths and total size to be freed.

### IPC Pattern: Tauri Commands

**Decision:** Use Tauri `#[tauri::command]` for all Rust-to-frontend communication, `tauri::AppHandle::emit` for streaming updates (size calculation progress).

**Rationale:** Commands are request/response (good for deletion, tree data fetch). Events are push-based (good for progressive size updates). Using both patterns is idiomatic Tauri 2.

---

## Confidence Assessment

| Area | Confidence | Notes |
|------|------------|-------|
| Tauri 2 stability on Windows | HIGH | Tauri 2.0 released October 2024; Windows is the primary target platform; widely used in production |
| React + MUI tree view capability | HIGH | `@mui/x-tree-view` v7 with checkbox and multi-select is well-documented and stable |
| `trash` crate for Recycle Bin | MEDIUM | Widely used, actively maintained as of mid-2025; verify it handles all edge cases (UNC paths, very long paths) with a spike |
| `walkdir` + `rayon` for folder scanning | HIGH | Standard Rust pattern for this use case; stable for years |
| Tauri 2 bundle size | MEDIUM | Training data says 3–8 MB; verify with a test build since WebView2 bootstrapper adds complexity |
| MUI v7 tree view lazy loading | MEDIUM | API was evolving in 2024/2025; verify current `RichTreeView` async loading API against official docs before building |

---

## Sources

- Tauri 2.0 release: https://tauri.app/blog/tauri-2-0-0-released/ (October 2024)
- MUI X Tree View docs: https://mui.com/x/react-tree-view/
- `trash` crate: https://crates.io/crates/trash
- `walkdir` crate: https://crates.io/crates/walkdir
- Windows App SDK stable channel: https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/stable-channel
- Tauri IPC commands: https://tauri.app/develop/calling-rust/

**Confidence note:** External verification was unavailable in this research session (tools restricted). All claims are based on training data through August 2025. Versions marked should be verified against current crate/npm registries before development begins — especially `@mui/x-tree-view` API surface and `trash` crate Windows edge cases.
