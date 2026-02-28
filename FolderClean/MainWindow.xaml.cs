using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FolderClean.Models;
using FolderClean.ViewModels;

namespace FolderClean;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void MyTreeView_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        var selectedNode = MyTreeView.SelectedItem as FolderNode;

        switch (e.Key)
        {
            // KBD-02: Space toggles checkbox with tri-state propagation
            case Key.Space:
                if (selectedNode is { IsSelectable: true })
                {
                    // null or false → true; true → false
                    selectedNode.IsChecked = selectedNode.IsChecked != true;
                    e.Handled = true;  // suppress WPF's built-in Space handling
                }
                break;

            // KBD-03: Delete (no Shift) → Send to Recycle Bin
            case Key.Delete when (e.KeyboardDevice.Modifiers & ModifierKeys.Shift) == 0:
                if (vm.SendToRecycleBinCommand.CanExecute(null))
                    vm.SendToRecycleBinCommand.Execute(null);
                e.Handled = true;  // prevent accidental system-level routing
                break;

            // KBD-04: Shift+Delete → Permanent Delete (opens confirmation dialog)
            // e.Handled = true also suppresses ApplicationCommands.Cut (Shift+Delete is its default gesture)
            case Key.Delete when (e.KeyboardDevice.Modifiers & ModifierKeys.Shift) != 0:
                if (vm.DeletePermanentlyCommand.CanExecute(null))
                    vm.DeletePermanentlyCommand.Execute(null);
                e.Handled = true;
                break;

            // KBD-05: Letter type-ahead — jump to first sibling starting with typed letter
            default:
                var ch = GetTypeAheadChar(e);
                if (ch != '\0')
                    HandleTypeAhead(ch, selectedNode, vm, e);
                break;
        }
    }

    // Returns 'A'-'Z' for Key.A-Key.Z with no Ctrl/Alt modifiers; '\0' otherwise.
    // Shift is intentionally allowed (user may hold Shift while typing — still navigates).
    private static char GetTypeAheadChar(KeyEventArgs e)
    {
        if ((e.KeyboardDevice.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)
            return '\0';
        if (e.Key >= Key.A && e.Key <= Key.Z)
            return (char)('A' + (e.Key - Key.A));
        return '\0';
    }

    private void HandleTypeAhead(char ch, FolderNode? selectedNode, MainViewModel vm, KeyEventArgs e)
    {
        // Get the sibling collection at the same level as selectedNode.
        // Root nodes: use vm.RootNodes. Child nodes: use parent.Children.
        var siblings = selectedNode?.Parent is { } parent
            ? (IEnumerable<FolderNode>)parent.Children
            : vm.RootNodes;

        var matches = siblings
            .Where(n => n.DisplayName.StartsWith(ch.ToString(), StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Always suppress WPF's native type-ahead (which searches all descendants, not siblings-only)
        e.Handled = true;

        if (matches.Count == 0) return;

        // If currently on a match, advance to the next one (cycles back to first at end).
        // If not on a match, jump to the first match.
        var currentIndex = selectedNode is not null ? matches.IndexOf(selectedNode) : -1;
        var target = matches[(currentIndex + 1) % matches.Count];

        var container = GetContainerForNode(target, selectedNode?.Parent);
        if (container is not null)
        {
            container.IsSelected = true;
            container.BringIntoView();
            container.Focus();
        }
    }

    // Gets the TreeViewItem container for a FolderNode at any nesting depth.
    //
    // Strategy: build the ancestor chain from root to the target's parent, then
    // walk down one level at a time using each node's own ItemContainerGenerator.
    // This handles arbitrary depth and avoids asking the root generator for items
    // it does not own directly.
    //
    // Returns null if any container along the path is virtualized (not yet realized)
    // — that is the expected silent no-op for scrolled-off items.
    private TreeViewItem? GetContainerForNode(FolderNode target, FolderNode? parent)
    {
        // Build the ancestor path from the immediate parent up to the root.
        // The list is ordered root-first so we can walk it top-down.
        var ancestorPath = new List<FolderNode>();
        var cursor = parent;
        while (cursor is not null)
        {
            ancestorPath.Insert(0, cursor);
            cursor = cursor.Parent;
        }

        // Walk from the TreeView root downward, resolving each level's container.
        ItemContainerGenerator generator = MyTreeView.ItemContainerGenerator;
        TreeViewItem? currentContainer = null;

        foreach (var ancestor in ancestorPath)
        {
            currentContainer = generator.ContainerFromItem(ancestor) as TreeViewItem;
            if (currentContainer is null) return null; // virtualized — give up
            generator = currentContainer.ItemContainerGenerator;
        }

        // Now generator belongs to the direct parent (or the TreeView itself for root nodes).
        return generator.ContainerFromItem(target) as TreeViewItem;
    }
}
