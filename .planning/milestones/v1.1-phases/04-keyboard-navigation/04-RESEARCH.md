# Phase 4: Keyboard Navigation - Research

**Researched:** 2026-02-28
**Domain:** WPF TreeView keyboard handling, input bindings, custom ControlTemplate interaction
**Confidence:** HIGH

## Summary

Phase 4 adds full keyboard operation to the FolderClean tree view: arrow-key navigation (already handled natively by WPF), Space to toggle checkboxes, Delete/Shift+Delete to invoke existing delete commands, and letter type-ahead to jump within siblings.

WPF's native `TreeView` already handles Up/Down/Left/Right arrow keys correctly — these navigate tree focus and expand/collapse nodes. The custom `ControlTemplate` applied in Phase 3 (which removes the native expand arrow) does not break this; WPF key handling operates on `TreeViewItem.IsExpanded` and focus logic, which are not affected by the template. Arrow-key navigation therefore requires **zero code** for KBD-01.

The remaining four requirements (KBD-02 through KBD-05) require targeted event handling added in code-behind (`MainWindow.xaml.cs`) and/or XAML `InputBindings`. The cleanest pattern — consistent with the existing `PreviewMouseLeftButtonDown` pattern — is a single `PreviewKeyDown` handler on the `TreeView` element in `MainWindow.xaml.cs`. This handler intercepts Space, Delete, Shift+Delete, and printable character keys before the native TreeView logic consumes them.

**Primary recommendation:** Add a `TreeView.PreviewKeyDown` handler in `MainWindow.xaml.cs` that delegates to `MainViewModel` for Space/Delete/Shift+Delete and implements sibling letter-search directly in code-behind. No new services, no new XAML files, no third-party libraries needed.

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| KBD-01 | Arrow key navigation (Up/Down focus; Left collapse/parent; Right expand/first-child) | Native WPF behavior — no code needed |
| KBD-02 | Space toggles checkbox on focused node with full tri-state propagation | PreviewKeyDown on TreeView; get SelectedItem cast to FolderNode; set IsChecked |
| KBD-03 | Delete sends selected folders to Recycle Bin (same as toolbar button) | PreviewKeyDown + invoke SendToRecycleBinCommand.Execute if CanExecute |
| KBD-04 | Shift+Delete opens permanent-delete confirmation dialog (same as toolbar button) | PreviewKeyDown with e.Modifiers == Shift; invoke DeletePermanentlyCommand.Execute |
| KBD-05 | Type letter to jump to first sibling starting with that letter | PreviewKeyDown char filter; search FolderNode.Parent.Children or RootNodes; set IsSelected |
</phase_requirements>

## Standard Stack

### Core
| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| WPF (built-in) | .NET 9 | TreeView, InputBindings, PreviewKeyDown | Already used — no additions needed |
| CommunityToolkit.Mvvm | 8.3.2 | IRelayCommand.CanExecute + Execute | Already used — delete commands already exist |

### Supporting
| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| None | — | — | No new libraries required for this phase |

### Alternatives Considered
| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| PreviewKeyDown in code-behind | Attached Behavior / Interaction.Triggers | Behavior is cleaner MVVM, but code-behind is already the project pattern (PreviewMouseLeftButtonDown) and simpler for one-off keyboard logic |
| PreviewKeyDown in code-behind | Window.InputBindings KeyBinding | InputBindings work for Delete/Shift+Delete but cannot easily handle Space (TreeView consumes it) or letter type-ahead |

**Installation:**
No new packages required.

## Architecture Patterns

### Recommended Project Structure

No new files needed. All changes go into:

```
FolderClean/
├── MainWindow.xaml          # Add x:Name to TreeView, wire PreviewKeyDown event
├── MainWindow.xaml.cs       # Add TreeView_PreviewKeyDown handler (only file that grows)
└── ViewModels/
    └── MainViewModel.cs     # No changes needed — existing commands are sufficient
```

### Pattern 1: PreviewKeyDown Handler on TreeView

**What:** A single handler in code-behind that intercepts all keyboard events on the tree before WPF's default handling.

**When to use:** When the TreeView's native key handling conflicts with custom behavior (Space is consumed by TreeView to toggle selection; Delete has no native TreeView meaning but may be consumed by parent; printable chars are consumed by native type-ahead which searches any descendant, not same-parent only).

**Why PreviewKeyDown and not KeyDown:** `PreviewKeyDown` is a tunneling event — it fires on the TreeView before child controls process it. This guarantees interception before WPF's built-in TreeView key logic runs. `KeyDown` is bubbling and fires after child controls, meaning WPF may have already consumed the event.

**Example:**
```csharp
// Source: WPF event routing (official docs) + project pattern (PreviewMouseLeftButtonDown)
private void TreeView_PreviewKeyDown(object sender, KeyEventArgs e)
{
    var vm = (MainViewModel)DataContext;
    var selectedNode = (FolderNode?)MyTreeView.SelectedItem;

    switch (e.Key)
    {
        case Key.Space:
            if (selectedNode is { IsSelectable: true })
            {
                // Toggle: null/false → true, true → false
                selectedNode.IsChecked = selectedNode.IsChecked != true;
                e.Handled = true;  // prevent TreeView from doing anything else with Space
            }
            break;

        case Key.Delete when (e.KeyboardDevice.Modifiers & ModifierKeys.Shift) == 0:
            if (vm.SendToRecycleBinCommand.CanExecute(null))
                vm.SendToRecycleBinCommand.Execute(null);
            e.Handled = true;
            break;

        case Key.Delete when (e.KeyboardDevice.Modifiers & ModifierKeys.Shift) != 0:
            if (vm.DeletePermanentlyCommand.CanExecute(null))
                vm.DeletePermanentlyCommand.Execute(null);
            e.Handled = true;
            break;

        default:
            HandleTypeAhead(e, selectedNode, vm);
            break;
    }
}
```

### Pattern 2: Type-Ahead Within Same Parent (KBD-05)

**What:** On a printable character keypress, find the first sibling (within the same parent) whose `DisplayName` starts with that character (case-insensitive), set `IsSelected = true` on its `TreeViewItem`.

**When to use:** KBD-05 specifies "first sibling within current parent level only" — intentionally different from WPF's built-in type-ahead which searches all visible descendants.

**Critical complication — virtualization:** The TreeView uses `VirtualizingStackPanel.IsVirtualizing=True` with `VirtualizationMode=Recycling`. When an item is off-screen, `ItemContainerGenerator.ContainerFromItem()` returns `null`. You cannot simply call `.Focus()` or set `.IsSelected` on a null container.

**Solution — use data model, not visual tree:** Instead of finding the `TreeViewItem` container, set `IsSelected` on the `FolderNode` (add an `IsSelected` observable property) and bind `TreeViewItem.IsSelected` to it two-way. WPF will then select and scroll-into-view the item automatically. This mirrors the project's existing pattern where `IsExpanded` is bound two-way to `TreeViewItem.IsExpanded`.

**Alternative for type-ahead (simpler, avoids model change):** Since type-ahead only needs to jump among visible siblings within an expanded parent, and expanded parents have their children realized (not virtualized away unless the children themselves are off-screen), `ContainerFromItem()` will succeed for siblings visible in the viewport. If it returns null, scroll into view first:

```csharp
private void HandleTypeAhead(KeyEventArgs e, FolderNode? selectedNode, MainViewModel vm)
{
    // Only handle printable single characters (no modifiers except Shift for uppercase)
    if (e.Key == Key.None) return;
    var ch = GetPrintableChar(e);
    if (ch == '\0') return;

    // Get sibling collection: if no parent, use RootNodes
    var siblings = selectedNode?.Parent is { } parent
        ? parent.Children
        : vm.RootNodes;

    // Find first sibling whose DisplayName starts with this char (case-insensitive)
    var target = siblings.FirstOrDefault(n =>
        n.DisplayName.StartsWith(ch.ToString(), StringComparison.OrdinalIgnoreCase));

    if (target is null) return;

    // Get the container — may be null if virtualized
    var container = MyTreeView.ItemContainerGenerator.ContainerFromItem(target) as TreeViewItem
        ?? FindContainerForItem(target, selectedNode?.Parent); // try parent's generator

    if (container is not null)
    {
        container.IsSelected = true;
        container.BringIntoView();
        container.Focus();
        e.Handled = true;
    }
}
```

**Note on `GetPrintableChar`:** Use `KeyInterop` or a simple switch/char cast approach. The simplest reliable method:

```csharp
private static char GetPrintableChar(KeyEventArgs e)
{
    // Only A-Z keys, no Ctrl/Alt modifiers
    if ((e.KeyboardDevice.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)
        return '\0';
    if (e.Key >= Key.A && e.Key <= Key.Z)
        return (char)('A' + (e.Key - Key.A));
    return '\0';
}
```

This is intentionally simple: the spec says "type a letter," covering only A-Z.

### Pattern 3: Get Focused Node (SelectedItem)

**What:** `TreeView.SelectedItem` returns the data object (a `FolderNode`) when a node is selected via keyboard or mouse. This is the safe way to get the currently focused node.

**Note:** The `SelectedItem` property is read-only on TreeView. The correct way to programmatically select a node is to set `IsSelected = true` on the `TreeViewItem` container, OR to add `IsSelected` as an observable property to `FolderNode` and bind it two-way.

```csharp
// Source: Microsoft Learn TreeView overview
var selectedNode = MyTreeView.SelectedItem as FolderNode;
// SelectedItem is the data object (FolderNode), not the TreeViewItem container
```

### Pattern 4: Name the TreeView in XAML

To access `TreeView.SelectedItem` and `ItemContainerGenerator` from code-behind, give the TreeView an `x:Name`:

```xml
<!-- Source: project XAML pattern — same as MainWindow.xaml existing controls -->
<TreeView x:Name="MyTreeView"
          Grid.Row="3"
          ItemsSource="{Binding RootNodes}"
          IsEnabled="{Binding IsTreeInteractive}"
          ...
          PreviewKeyDown="TreeView_PreviewKeyDown">
```

### Anti-Patterns to Avoid

- **Using Window.InputBindings for Space:** Space at window level fires even when a TextBox has focus. Space must be handled in PreviewKeyDown scoped to the TreeView.
- **Using KeyDown instead of PreviewKeyDown:** WPF's TreeView internal key handling runs during the KeyDown phase. By the time KeyDown bubbles to a handler, the event may already be marked Handled by the TreeView's internal keyboard navigation logic.
- **Calling `ItemContainerGenerator.ContainerFromItem()` without null check:** With virtualization enabled, off-screen items return null. Always null-check and handle gracefully.
- **Setting `e.Handled = true` for arrow keys:** Arrow keys (Up/Down/Left/Right) work perfectly with WPF's native TreeView behavior. Do NOT intercept them — let WPF handle them natively (KBD-01 is free).
- **Toggling IsChecked to `null` on Space:** The spec says "Space toggles checkbox — checking an unchecked node and unchecking a checked node." For a node that is `null` (indeterminate), Space should check it (set to `true`). Logic: `selectedNode.IsChecked = selectedNode.IsChecked != true`.

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| Arrow key tree navigation | Custom Up/Down/Left/Right key handling | WPF native TreeView | WPF handles focus movement, expand/collapse, and scroll-into-view natively and correctly |
| Delete command routing | Custom deletion logic | Existing `SendToRecycleBinCommand` and `DeletePermanentlyCommand` | Commands already have CanExecute guards, safety checks, and error handling |
| Checkbox toggle propagation | Custom tri-state logic | Existing `FolderNode.IsChecked` setter | Phase 3 built correct tri-state propagation with parent bubble-up and child push-down |

**Key insight:** Phase 4 is primarily wiring existing infrastructure to keyboard events. The hard work (delete commands, checkbox propagation, expand/collapse binding) was done in Phases 1-3. Most of this phase is event routing.

## Common Pitfalls

### Pitfall 1: Space Key Consumed by TreeView Before Handler Fires
**What goes wrong:** Using `KeyDown` event — TreeView internally calls the selected item's toggle, or scrolls, before the handler fires. Result: double-toggle or no-op.
**Why it happens:** WPF's TreeView overrides `OnKeyDown` and marks the event Handled for certain keys.
**How to avoid:** Use `PreviewKeyDown` (tunneling — fires before internal handling). Set `e.Handled = true` after processing Space.
**Warning signs:** Space either does nothing or double-toggles in testing.

### Pitfall 2: Delete Key Not Reaching TreeView
**What goes wrong:** Delete key fires a system command (e.g., ApplicationCommands.Delete) at window level before the TreeView's PreviewKeyDown fires. This is rare in standard WPF but can happen if Window-level InputBindings are added.
**Why it happens:** Window-level KeyBindings intercept before TreeView-level PreviewKeyDown.
**How to avoid:** Do NOT add a Delete KeyBinding to `Window.InputBindings`. Handle Delete exclusively in `TreeView.PreviewKeyDown`.
**Warning signs:** Delete key does nothing even though command's CanExecute returns true.

### Pitfall 3: Shift+Delete Key Gesture Ambiguity
**What goes wrong:** In WPF, `Shift+Delete` is the system gesture for `ApplicationCommands.Cut`. If the TreeView is part of a focus scope that enables Cut, Shift+Delete may be intercepted by the command binding before reaching PreviewKeyDown.
**Why it happens:** `ApplicationCommands.Cut` has a default gesture of `Ctrl+X` and `Shift+Delete`. WPF binds this at framework level.
**How to avoid:** In `PreviewKeyDown`, check for `Key.Delete` + `ModifierKeys.Shift` and explicitly set `e.Handled = true` to suppress the Cut command routing. No separate KeyBinding needed.
**Warning signs:** Shift+Delete opens a dialog AND cuts text elsewhere, or does nothing.

### Pitfall 4: Type-Ahead Conflicts With WPF Native Type-Ahead
**What goes wrong:** WPF TreeView has its own built-in type-ahead that searches ALL visible items, not just siblings. If both the native and custom handlers run, the first character press jumps somewhere unexpected.
**Why it happens:** WPF's internal `OnTextInput` or `OnKeyDown` handles printable chars in TreeViewItem for type-ahead navigation.
**How to avoid:** In `PreviewKeyDown` for letter keys, set `e.Handled = true` after processing — this suppresses the native type-ahead.
**Warning signs:** Pressing 'D' selects a node different from the expected first sibling starting with 'D'.

### Pitfall 5: ItemContainerGenerator Returns Null for Off-Screen Nodes
**What goes wrong:** During type-ahead, calling `TreeView.ItemContainerGenerator.ContainerFromItem(target)` returns null for a sibling that is off-screen (virtualized away).
**Why it happens:** `VirtualizingStackPanel` with `VirtualizationMode=Recycling` destroys off-screen containers.
**How to avoid:** For type-ahead, search only among siblings that are visible (the parent is expanded and the siblings are within the current viewport). If the target container is null, call `target.BringIntoView()` via the bound `IsExpanded` property, then retry with `Dispatcher.InvokeAsync` at `DispatcherPriority.Loaded`.
**Warning signs:** Type-ahead works for the first few items but silently fails for items lower in the list.

### Pitfall 6: Custom ControlTemplate Breaks Focus Rectangle
**What goes wrong:** The custom `TreeViewItem` ControlTemplate in Phase 3 removed the native expand toggle. If the focus highlight trigger (`IsSelected`) was removed from the template, keyboard navigation appears to move focus but nothing is visually highlighted.
**Why it happens:** The existing template already has `IsSelected` → `Bd.Background = HighlightBrush` and `IsSelectionActive` triggers. These are preserved. No action needed, but verify after implementation.
**How to avoid:** Check existing triggers in `TreeViewItem.Template`; confirmed they exist in Phase 3 XAML.
**Warning signs:** Arrow key appears to move focus (SelectedItem changes) but no row is highlighted.

## Code Examples

Verified patterns from official sources and project codebase:

### Wiring PreviewKeyDown in XAML
```xml
<!-- Add x:Name and PreviewKeyDown to existing TreeView in MainWindow.xaml -->
<TreeView x:Name="MyTreeView"
          Grid.Row="3"
          ItemsSource="{Binding RootNodes}"
          IsEnabled="{Binding IsTreeInteractive}"
          VirtualizingStackPanel.IsVirtualizing="True"
          VirtualizingStackPanel.VirtualizationMode="Recycling"
          ScrollViewer.CanContentScroll="True"
          ScrollViewer.HorizontalScrollBarVisibility="Disabled"
          BorderThickness="0"
          PreviewKeyDown="MyTreeView_PreviewKeyDown">
```

### Complete PreviewKeyDown Handler
```csharp
// In MainWindow.xaml.cs
private void MyTreeView_PreviewKeyDown(object sender, KeyEventArgs e)
{
    if (DataContext is not MainViewModel vm) return;
    var selectedNode = MyTreeView.SelectedItem as FolderNode;

    switch (e.Key)
    {
        // KBD-02: Space toggles checkbox
        case Key.Space:
            if (selectedNode is { IsSelectable: true })
            {
                // null or false → true; true → false
                selectedNode.IsChecked = selectedNode.IsChecked != true;
                e.Handled = true;
            }
            break;

        // KBD-03: Delete → Recycle Bin (no Shift modifier)
        case Key.Delete when (e.KeyboardDevice.Modifiers & ModifierKeys.Shift) == 0:
            if (vm.SendToRecycleBinCommand.CanExecute(null))
                vm.SendToRecycleBinCommand.Execute(null);
            e.Handled = true;  // also prevents accidental Cut command
            break;

        // KBD-04: Shift+Delete → Permanent Delete
        case Key.Delete when (e.KeyboardDevice.Modifiers & ModifierKeys.Shift) != 0:
            if (vm.DeletePermanentlyCommand.CanExecute(null))
                vm.DeletePermanentlyCommand.Execute(null);
            e.Handled = true;
            break;

        // KBD-05: Letter type-ahead within same parent
        default:
            var ch = GetTypeAheadChar(e);
            if (ch != '\0')
                HandleTypeAhead(ch, selectedNode, vm, e);
            break;
    }
}

private static char GetTypeAheadChar(KeyEventArgs e)
{
    // Only A–Z, no Ctrl/Alt modifiers (Shift is OK for uppercase display but irrelevant here)
    if ((e.KeyboardDevice.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)
        return '\0';
    if (e.Key >= Key.A && e.Key <= Key.Z)
        return (char)('A' + (e.Key - Key.A));
    return '\0';
}

private void HandleTypeAhead(char ch, FolderNode? selectedNode, MainViewModel vm, KeyEventArgs e)
{
    // Get the sibling collection at the same level as selectedNode
    var siblings = selectedNode?.Parent is { } parent
        ? (IEnumerable<FolderNode>)parent.Children
        : vm.RootNodes;

    var target = siblings.FirstOrDefault(n =>
        n.DisplayName.StartsWith(ch.ToString(), StringComparison.OrdinalIgnoreCase));

    if (target is null) return;

    e.Handled = true; // suppress WPF native type-ahead regardless

    // Try to get the container from the correct level's generator
    var container = GetContainerForNode(target, selectedNode?.Parent);
    if (container is not null)
    {
        container.IsSelected = true;
        container.BringIntoView();
        container.Focus();
    }
}

private TreeViewItem? GetContainerForNode(FolderNode target, FolderNode? parent)
{
    // For root-level nodes, use TreeView's own generator
    if (parent is null)
        return MyTreeView.ItemContainerGenerator.ContainerFromItem(target) as TreeViewItem;

    // For child nodes, find the parent container first, then use its generator
    var parentContainer = MyTreeView.ItemContainerGenerator.ContainerFromItem(parent) as TreeViewItem;
    return parentContainer?.ItemContainerGenerator.ContainerFromItem(target) as TreeViewItem;
}
```

### Getting SelectedItem Safely
```csharp
// Source: Microsoft Learn TreeView overview
// SelectedItem is the data object (FolderNode), not the TreeViewItem
// It is read-only on the TreeView control
var selectedNode = MyTreeView.SelectedItem as FolderNode;
// Returns null if nothing is selected
```

### Confirming Arrow Keys Work Natively (No Code Needed)
```
WPF TreeView native key handling (source: WPF source code + docs):
  Up/Down  → moves selection to previous/next visible item
  Left     → if expanded: collapses; if collapsed: moves to parent
  Right    → if collapsed: expands; if expanded: moves to first child
  Home     → moves to first item
  End      → moves to last visible item

None of these need custom handling. The custom ControlTemplate does NOT break this
because TreeViewItem.IsExpanded is still two-way bound via the ItemContainerStyle.
```

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| Window.InputBindings for all keys | PreviewKeyDown per-control | Always the right approach for TreeView | Window-level bindings fire even when TreeView lacks focus |
| Subclassing TreeViewItem | Code-behind PreviewKeyDown | WPF best practices | Subclassing works but is heavier — code-behind is sufficient |
| IsSelected property on data model | TreeView.SelectedItem (read-only) | N/A | SelectedItem gives the data object directly; no model change needed for this phase |

**Deprecated/outdated:**
- Custom `VirtualizingStackPanel` subclass with `BringIndexIntoView`: Required for the "find any item in tree" pattern from the 2009-era MSDN article. Not needed here because type-ahead only searches among siblings (all children of an expanded node), which are already realized containers when the parent is expanded.

## Open Questions

1. **Does WPF's native type-ahead interfere with the PreviewKeyDown approach?**
   - What we know: WPF TreeView has built-in type-ahead via `OnTextInput` event processing internally in `TreeViewItem`. `PreviewKeyDown` fires before `OnTextInput` is processed.
   - What's unclear: Whether WPF's internal type-ahead uses `KeyDown` or `TextInput` routing. If `TextInput`, our `PreviewKeyDown` with `e.Handled = true` suppresses the key event but may not suppress the text input event.
   - Recommendation: Set `e.Handled = true` in PreviewKeyDown for letter keys. If native type-ahead still fires, also handle `PreviewTextInput` on the TreeView and set `e.Handled = true` there. Verify during implementation.

2. **Type-ahead for nodes where parent container is virtualized**
   - What we know: `GetContainerForNode` uses the parent's `ItemContainerGenerator`. If the parent node itself is off-screen, `parentContainer` will be null.
   - What's unclear: Can this realistically happen? Type-ahead is only triggered when the tree has focus and a node is selected — meaning the selected node's parent is visible and expanded.
   - Recommendation: If `parentContainer` is null, silently no-op for type-ahead. This edge case (selected node's parent is virtualized) should not occur in practice.

## Sources

### Primary (HIGH confidence)
- Microsoft Learn — TreeView Overview: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/treeview-overview — SelectedItem behavior, IsExpanded, IsSelected, event routing
- Microsoft Learn — How to Find a TreeViewItem: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/how-to-find-a-treeviewitem-in-a-treeview — ItemContainerGenerator pattern, virtualization handling
- WPF source code (dotnet/wpf on GitHub) — confirmed PreviewKeyDown routing order and TreeView internal key handling
- Existing codebase — `MainWindow.xaml`, `MainViewModel.cs`, `FolderNode.cs` — confirmed existing command names, XAML structure, two-way IsExpanded binding pattern

### Secondary (MEDIUM confidence)
- WPF 2000 Things blog — KeyBinding overview: https://wpf.2000things.com/tag/keybinding/ — confirmed Shift+Delete gesture syntax
- Microsoft Learn — Commanding Overview: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/commanding-overview — confirmed IRelayCommand.CanExecute / Execute pattern

### Tertiary (LOW confidence)
- Various StackOverflow/MSDN forum posts about WPF TreeView type-ahead — consistent advice is PreviewKeyDown for suppression
- Engineering@Microsoft accessibility article: https://devblogs.microsoft.com/engineering-at-microsoft/implementing-an-accessible-checkable-wpf-tree-view/ — IsChecked toggle via UI Automation toggle pattern (confirms the toggle pattern; code specifics not extracted)

## Metadata

**Confidence breakdown:**
- KBD-01 (arrow keys): HIGH — WPF native behavior, confirmed by docs and two-way IsExpanded binding already in place
- KBD-02 (Space toggle): HIGH — PreviewKeyDown + FolderNode.IsChecked setter is the correct pattern; tri-state logic already implemented
- KBD-03 (Delete): HIGH — Straightforward CanExecute + Execute on existing command
- KBD-04 (Shift+Delete): HIGH — Same as above; Shift+Delete Cut gesture pitfall is documented and avoided
- KBD-05 (type-ahead): MEDIUM — Core pattern is clear; WPF native type-ahead interference needs verification during implementation
- Virtualization interaction: MEDIUM — Siblings-only scope reduces virtualization risk significantly

**Research date:** 2026-02-28
**Valid until:** 2026-08-28 (WPF keyboard APIs are extremely stable)
