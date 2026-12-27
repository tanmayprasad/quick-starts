using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>
/// The key bar on the phone's Control screen: one bar of keys and shortcuts, and which of them the phone shows. The list
/// lives here, in the PC's data folder; the phone only shows what is switched on and picks up a change by itself.
/// </summary>
public partial class MainWindow
{
    private LayoutEditor? _layoutEditor;

    /// <summary>The Control page's layout editor: made the first time it is needed, and read again each time the page opens.</summary>
    private void ShowLayout()
    {
        if (_layoutEditor == null)
        {
            _layoutEditor = new LayoutEditor(() => ShortcutStore.Visible(ShortcutStore.Load(DataDir.Default)).Select(s => s.Label).ToList());
            LayoutHost.Content = _layoutEditor;
        }
        else _layoutEditor.Reload();
    }

    private void ShowShortcuts()
    {
        ShortcutList.Children.Clear();
        OffList.Children.Clear();
        var shortcuts = ShortcutStore.Load(DataDir.Default);
        NoShortcuts.Visibility = shortcuts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        // The search box narrows the list; while it is used the rows cannot be dragged (their places would be the filtered ones).
        var filter = KeyFilter.Text.Trim();
        KeyFilterHint.Visibility = filter.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearKeyFilter.Visibility = filter.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        var matching = filter.Length == 0 ? null : ShortcutStore.Search(shortcuts, filter).ToHashSet();
        // Two groups: what is on the bar (in bar order, draggable) and what is kept but switched off.
        var onIndexes = Enumerable.Range(0, shortcuts.Count).Where(i => shortcuts[i].Show).ToList();
        for (var i = 0; i < shortcuts.Count; i++)
        {
            if (matching != null && !matching.Contains(shortcuts[i])) continue;
            (shortcuts[i].Show ? ShortcutList : OffList).Children.Add(ShortcutCard(shortcuts, i, reorder: matching == null && shortcuts[i].Show, onIndexes));
        }
        OnHeader.Visibility = ShortcutList.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        OffHeader.Visibility = OffList.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        OnHeader.Text = matching == null ? $"On the bar  {onIndexes.Count}" : "On the bar";
        OffHeader.Text = matching == null ? $"Not on the bar  {shortcuts.Count - onIndexes.Count}" : "Not on the bar";
        if (matching != null && ShortcutList.Children.Count + OffList.Children.Count == 0)
            ShortcutList.Children.Add(new TextBlock { Text = "No key in your list matches. Use Add, then Find a key or shortcut, to add one.", Style = (Style)FindResource("Note"), Margin = new Thickness(0, 4, 0, 0) });
        AddShortcutButton.IsEnabled = shortcuts.Count < ShortcutStore.MaxShortcuts;
        BarPreview.Children.Clear();
        foreach (var item in shortcuts.Where(x => x.Show))
        {
            var chip = new Border { CornerRadius = new CornerRadius(8), Background = (System.Windows.Media.Brush)FindResource("Soft"), Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 2, 8, 2) };
            chip.Child = new TextBlock { Text = item.Label, VerticalAlignment = VerticalAlignment.Center };
            BarPreview.Children.Add(chip);
        }
        _layoutEditor?.RefreshKeys();
        var shown = shortcuts.Count(s => s.Show);
        ShownCount.Visibility = shortcuts.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ShownCount.Text = shown == 0 ? "Nothing is switched on, so the phone shows no bar." : $"{shown} of {shortcuts.Count} shown on the phone.";
    }

    private UIElement ShortcutCard(List<ShortcutDef> all, int index, bool reorder, List<int> onIndexes)
    {
        var shortcut = all[index];
        var card = new Border { Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(16, 10, 12, 10) };
        var row = new DockPanel();
        card.Child = row;

        // The switch first (left), then the name; the buttons are added from the right, so Delete ends at the edge.
        // Drag the grip to move it; the keyboard works too (focus the grip, then Up and Down).
        var grip = DragReorder.Grip(card, $"Move {shortcut.Label}");
        DockPanel.SetDock(grip, Dock.Left);
        if (reorder) row.Children.Add(grip);
        if (reorder) DragReorder.Attach(ShortcutList, card, grip, (from, to, byKeyboard) =>
        {
            Change(list =>
            {
                // from and to are places among the keys on the bar; the full list also holds the ones switched off.
                var moved = list[onIndexes[from]];
                list.RemoveAt(onIndexes[from]);
                list.Insert(onIndexes[to], moved);
            });
            // The list was drawn again: after a keyboard move, put the keyboard back on the same row's grip.
            if (byKeyboard) Dispatcher.BeginInvoke(() => GripAt(to)?.Focus());
        });
        var show = new CheckBox { IsChecked = shortcut.Show, Style = (Style)FindResource("Switch"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        AutomationProperties.SetName(show, shortcut.Show ? $"Show {shortcut.Label} on the phone" : $"Add {shortcut.Label} to the bar");
        show.Click += (_, _) => Change(list => list[index] = list[index] with { Show = show.IsChecked == true });
        DockPanel.SetDock(show, Dock.Left);
        row.Children.Add(show);
        if (!shortcut.Show) card.Padding = new Thickness(16, 6, 12, 6);   // kept keys are a compact list

        // One Edit icon; Delete lives inside the Edit window, where it can be undone from the bar above the list.
        var edit = new Button { Content = "\uE70F", FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, Style = (Style)FindResource("Secondary"), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MinWidth = 40, Width = 40, Padding = new Thickness(0), ToolTip = "Edit" };
        AutomationProperties.SetName(edit, $"Edit {shortcut.Label}");
        edit.Click += (_, _) =>
        {
            var dialog = new ShortcutDialog(shortcut) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            if (dialog.Deleted)
            {
                Change(list => list.RemoveAt(index));
                OfferUndo(shortcut, index);
            }
            else Change(list => list[index] = dialog.Result!);
        };
        DockPanel.SetDock(edit, Dock.Right);
        row.Children.Add(edit);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = shortcut.Label, Style = (Style)FindResource("CardTitle") });
        text.Children.Add(new TextBlock { Text = Describe(shortcut), Style = (Style)FindResource("Note") });
        row.Children.Add(text);
        return card;
    }

    private ShortcutDef? _undoItem;
    private int _undoAt;
    private readonly System.Windows.Threading.DispatcherTimer _undoTimer = new() { Interval = TimeSpan.FromSeconds(8) };

    /// <summary>A deleted key can be brought back for eight seconds.</summary>
    private void OfferUndo(ShortcutDef item, int at)
    {
        _undoItem = item;
        _undoAt = at;
        UndoText.Text = $"Deleted \"{item.Label}\".";
        UndoBar.Visibility = Visibility.Visible;
        _undoTimer.Stop();
        _undoTimer.Tick -= OnUndoExpired;
        _undoTimer.Tick += OnUndoExpired;
        _undoTimer.Start();
    }

    private void OnUndoExpired(object? sender, EventArgs e)
    {
        _undoTimer.Stop();
        UndoBar.Visibility = Visibility.Collapsed;
        _undoItem = null;
    }

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        if (_undoItem is { } item)
            Change(list => { if (list.Count < ShortcutStore.MaxShortcuts) list.Insert(Math.Min(_undoAt, list.Count), item); });
        OnUndoExpired(null, EventArgs.Empty);
    }

    private void OnClearKeyFilter(object sender, RoutedEventArgs e)
    {
        KeyFilter.Clear();
        KeyFilter.Focus();
    }

    private void OnKeyFilter(object sender, TextChangedEventArgs e)
    {
        if (ShortcutList != null) ShowShortcuts();
    }

    private Border? GripAt(int index) =>
        index >= 0 && index < ShortcutList.Children.Count && ShortcutList.Children[index] is Border { Child: DockPanel row }
            ? row.Children.OfType<Border>().FirstOrDefault(b => b.Cursor == Cursors.SizeAll)
            : null;

    private static string Describe(ShortcutDef s) => ShortcutStore.Describe(s);

    private void Change(Action<List<ShortcutDef>> edit)
    {
        var list = ShortcutStore.Load(DataDir.Default);
        edit(list);
        ShortcutStore.Save(DataDir.Default, list);
        ShowShortcuts();
    }

    private void OnAddKeyMenu(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = AddShortcutButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void Item(string title, string note, Action act, ItemsControl? parent = null)
        {
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = title });
            if (note.Length > 0)
            {
                var sub = new TextBlock { Text = note, FontSize = 12 };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                panel.Children.Add(sub);
            }
            var item = new MenuItem { Header = panel };
            AutomationProperties.SetName(item, title);
            item.Click += (_, _) => act();
            (parent ?? menu).Items.Add(item);
        }
        void NewButton(string start)
        {
            var dialog = new ShortcutDialog(null, start) { Owner = this };
            if (dialog.ShowDialog() == true) Change(list => list.Add(dialog.Result!));
        }
        Item("Find a key or shortcut", "Search every key and shortcut", () =>
        {
            var picker = new KeyPickerDialog(ShortcutStore.Load(DataDir.Default)) { Owner = this };
            if (picker.ShowDialog() != true) return;
            Change(list =>
            {
                foreach (var pick in picker.Picked)
                {
                    var at = list.FindIndex(x => x.Label.Equals(pick.Label, StringComparison.OrdinalIgnoreCase));
                    if (at >= 0) list[at] = list[at] with { Show = true };
                    else if (list.Count < ShortcutStore.MaxShortcuts) list.Add(pick);
                }
            });
        });
        Item("Record a shortcut", "Press the keys on this keyboard", () => NewButton("record"));
        var common = new MenuItem { Header = "Common shortcuts" };
        foreach (var (label, keys) in ShortcutStore.Common.Where(c => ShortcutStore.Problem(new ShortcutDef(c.Label, [.. c.Keys])) == null))
        {
            var k = keys;
            var l = label;
            var m = new MenuItem { Header = $"{l}  ({string.Join("+", k)})" };
            m.Click += (_, _) => Change(list =>
            {
                var at = list.FindIndex(s => s.Label.Equals(l, StringComparison.OrdinalIgnoreCase));
                if (at >= 0) list[at] = list[at] with { Show = true };
                else if (list.Count < ShortcutStore.MaxShortcuts) list.Add(new ShortcutDef(l, [.. k]));
            });
            common.Items.Add(m);
        }
        menu.Items.Add(common);
        Item("Type text", "Types a word or phrase", () => NewButton("text"));
        Item("Several steps", "Keys, text and waits in a row", () => NewButton("steps"));
        menu.IsOpen = true;
    }

    private void OnMoreKeyMenu(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void Item(string header, RoutedEventHandler click)
        {
            var item = new MenuItem { Header = header };
            item.Click += click;
            menu.Items.Add(item);
        }
        Item("Show all", OnShowAllShortcuts);
        Item("Hide all", OnHideAllShortcuts);
        menu.Items.Add(new Separator());
        Item("Restore the original bar", OnRestoreShortcuts);
        menu.IsOpen = true;
    }

    private void OnShowAllShortcuts(object sender, RoutedEventArgs e) => Change(list => { for (var i = 0; i < list.Count; i++) list[i] = list[i] with { Show = true }; });

    private void OnHideAllShortcuts(object sender, RoutedEventArgs e) => Change(list => { for (var i = 0; i < list.Count; i++) list[i] = list[i] with { Show = false }; });

    private void OnRestoreShortcuts(object sender, RoutedEventArgs e)
    {
        if (!MessageDialog.Show(this, "Restore the original bar?", "Your own keys and shortcuts are replaced, and what is switched on goes back to the original choice.", confirm: true, okText: "Restore")) return;
        Change(list =>
        {
            list.Clear();
            list.AddRange(ShortcutStore.Defaults());
        });
    }
}
