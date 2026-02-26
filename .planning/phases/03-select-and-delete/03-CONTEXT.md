# Phase 3: Select & Delete - Context

**Gathered:** 2026-02-26
**Status:** Ready for planning

<domain>
## Phase Boundary

Users can select multiple folders via checkboxes in the tree and batch-delete them — either to the Recycle Bin (no confirmation) or permanently (confirmation required) — with a progress indicator during deletion and a full error report afterward. Selection, deletion UI, and results reporting are all in scope. Undo, scheduling, and search/filter are separate phases.

</domain>

<decisions>
## Implementation Decisions

### Selection mechanics
- When a parent is checked and some children are protected (system paths, access denied): skip protected children silently (they stay unchecked with greyed lock icon), parent becomes indeterminate, and a status bar notice reads "X protected folders skipped"
- No select-all gesture — no Ctrl+A, no "Select All" button. Users check folders explicitly. (Safety default: prevents accidental mass deletion.)
- Space bar toggles the checkbox on the focused tree node (standard keyboard behavior; arrow keys navigate)
- The summary bar (folder count + size) counts only deletable selections — protected children excluded from the number

### Delete action UX
- Delete actions are available in two places: toolbar buttons AND right-click context menu on tree nodes
- Two distinct actions: "Send to Recycle Bin" and "Delete Permanently"
- Permanent delete confirmation dialog: shows total folder count + total combined size + "This cannot be undone. Are you sure?" + Yes/No. Does NOT list individual folder names.
- Cancellation: once deletion starts, a Cancel button replaces the delete buttons. Already-deleted folders stay deleted; remaining folders are skipped. Results show what completed before cancel.
- During deletion: status bar shows a progress bar and "Deleting X of Y folders…" counter. Tree is non-interactive while deletion runs.

### Post-delete tree state
- After deletion completes (or is cancelled): a prompt appears offering "Rescan" or "Skip" — user chooses whether to rescan the same root or leave the tree as-is
- Results shown in status bar: "Deleted X folders (Y GB freed). Z failed." Minimal, non-disruptive.
- No live tree mutations during deletion (nodes do not disappear one-by-one as folders are deleted)

### Error handling
- Auto-retry once on failure before reporting a folder as failed
- Error location: status bar summary only — "X failed" text after completion
- Error details: clicking the "X failed" text opens a modal listing each failed folder's path and error reason (e.g., "Access denied", "File in use")
- Recycle Bin failures and permanent delete failures use the same reporting pattern — same UI, different error reason text

### Claude's Discretion
- Exact visual design of toolbar buttons (icons, labels, layout)
- Right-click context menu structure and any additional items
- Checkbox and tri-state visual rendering within WPF TreeView
- Exact animation or transition when deletion progress starts
- Recycle Bin API choice (IFileOperation COM vs SHFileOperation vs Shell32 wrapper)

</decisions>

<specifics>
## Specific Ideas

- Confirmation dialog should be quick to dismiss — count + size + yes/no, no folder list (user knows what they selected)
- Rescan prompt after deletion gives the user control over when the tree refreshes vs. just walking away

</specifics>

<deferred>
## Deferred Ideas

- None — discussion stayed within phase scope

</deferred>

---

*Phase: 03-select-and-delete*
*Context gathered: 2026-02-26*
