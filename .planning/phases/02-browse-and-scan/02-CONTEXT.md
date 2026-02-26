# Phase 2: Browse & Scan - Context

**Gathered:** 2026-02-25
**Status:** Ready for planning

<domain>
## Phase Boundary

Users open any folder via a folder picker, see its complete subfolder tree with size and metadata in a column-based view, and sort nodes to identify what to delete. Checkbox selection and deletion are Phase 3. This phase is browse-and-inspect only.

</domain>

<decisions>
## Implementation Decisions

### Scan strategy
- Hybrid two-pass: scan 2–3 levels deep first (fast initial load with real sizes), then continue scanning deeper levels in the background
- Background continuation fills in deeper nodes progressively as scan proceeds
- Auto-scan starts immediately when user picks a folder via the folder picker — no separate Scan button
- Tree is read-only (no interaction) while a scan is running or paused; interaction unlocks when scan completes or is cancelled
- Opening a new folder while a scan is in progress cancels the current scan and starts fresh

### Pause/Resume
- Status bar shows Pause and Cancel buttons while a scan is active
- Pause stops the background scan (freeing disk I/O for other apps) while preserving scanned data in the tree
- Resume picks up the scan from where it paused
- Cancel discards the scan; user can open a new folder or rescan
- Use case: user may need to pause to free disk bandwidth for other activities, then resume later

### Sorting
- Column headers drive sorting — clicking a column header sorts by that column; clicking again reverses direction (File Explorer convention)
- Sort applies within each level independently (each folder's immediate children are sorted relative to their siblings, not globally)
- Default sort on load: Name ascending (alphabetical)
- When the user expands a folder while a sort is active, that folder's children appear pre-sorted by the active sort

### Tree node layout
- Single-line per node in a column-based layout (TreeListView style)
- Columns: **Name** | **Size** | **Files** | **Last Modified**
- Size = total recursive size of folder and all nested content (what WinDirStat/TreeSize show)
- Files = total recursive file count (all files in folder and all subfolders)
- While a node's data is still being computed: display "Scanning…" in Size and Files columns
- No expand/collapse arrow on leaf folders (folders with zero subfolders) — standard Windows Explorer behavior

### Icons and visual indicators
- Standard folder icon on all nodes
- Protected folders (SafetyService denylist): folder icon + lock overlay, greyed-out text
- Access-denied folders (ScanService DeniedPaths): folder icon + lock overlay, greyed-out text (same visual as protected)
- No status bar count for access-denied folders — tree visual is sufficient

### Empty states
- Leaf folders (no subfolders): no expand arrow — they appear as non-expandable nodes in the tree
- Root folder has no subfolders: tree area is blank — no message shown
- Root folder has not been selected yet: show existing "empty state" from Phase 1 (the initial open prompt)

### Claude's Discretion
- Exact depth for the initial fast-scan pass (2 or 3 levels — choose based on typical performance characteristics)
- Lock icon asset choice (built-in WPF geometry or image resource)
- Column widths and minimum/default sizes
- Exact pause/resume button placement within the status bar
- How "Scanning…" transitions to the real value (animate or instant swap)

</decisions>

<specifics>
## Specific Ideas

- File Explorer column-header sort pattern is the explicit reference — users expect click-to-sort, click-again-to-reverse
- Windows Explorer expand-arrow behavior is the explicit reference — no arrow if no children
- Pause motivation is disk I/O relief, not just a convenience — the scan can noticeably slow down other disk-intensive apps

</specifics>

<deferred>
## Deferred Ideas

None — discussion stayed within phase scope.

</deferred>

---

*Phase: 02-browse-and-scan*
*Context gathered: 2026-02-25*
