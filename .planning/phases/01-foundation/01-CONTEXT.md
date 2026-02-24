# Phase 1: Foundation - Context

**Gathered:** 2026-02-24
**Status:** Ready for planning

<domain>
## Phase Boundary

Async scan engine infrastructure, progress feedback, and the safety layer. No user-facing feature work — this phase builds the scaffold and establishes patterns all subsequent phases depend on.

Requirements in scope: SAFE-01, SAFE-02, SCAN-04, SCAN-05

</domain>

<decisions>
## Implementation Decisions

### App startup state
- Window opens to an empty state (no auto-launching folder picker)
- Centered "Browse folder" button with a short instruction above it (e.g. "Select a folder to scan and clean up")
- Window title is always "FolderClean" — static, no dynamic path in title bar
- Empty state is minimal: instruction text + button, no branding/logo

### Scan progress style
- Phase 1: spinner while scan is initializing, switches to live folder counter once folders start coming in ("Scanned 342 folders...")
- Progress indicator lives in a status bar at the bottom of the window
- A Cancel button appears next to the progress indicator during scanning
- After scan completes: status bar shows a summary (e.g. "Scan complete — 1,204 folders, 48.2 GB")

### Protected path behavior
- Protected folders appear in the tree but are grayed out with their checkbox disabled
- A tooltip on hover explains why the folder cannot be selected
- Protected paths (hardcoded denylist): C:\Windows, C:\Program Files, C:\Program Files (x86), C:\Users\[user]\AppData
- **Protection applies to the parent folder only** — subfolders inside a protected parent (e.g. C:\Program Files\SomeApp\logs) are still selectable and deletable
- Access-denied folders during scan (SAFE-02): skipped with a visible indicator in the tree (not hidden, not a crash)

### Claude's Discretion
- Exact tooltip copy for protected paths
- Visual style of the grayed-out state (color, icon, opacity)
- Exact visual indicator for access-denied scan errors
- Empty state layout proportions and typography

</decisions>

<specifics>
## Specific Ideas

- The protection model is "protect the exact path, not the subtree" — so users can still clean up junk inside Program Files without the app blocking everything under it
- Status bar is the persistent home for all feedback: scan progress during scan, scan summary after scan, selection summary once user starts selecting (Phase 3)

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope.

</deferred>

---

*Phase: 01-foundation*
*Context gathered: 2026-02-24*
