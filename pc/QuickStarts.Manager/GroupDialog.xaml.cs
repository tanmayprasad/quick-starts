using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using QuickStarts.Core;
using QuickStarts.Core.Plugins;
using GroupItem = QuickStarts.Core.GroupItem;

namespace QuickStarts.Manager;

/// <summary>Makes or changes a group: which apps, in what order, how long to wait, and a plugin's choice if it has one.</summary>
public partial class GroupDialog : Window
{
    private static readonly int[] Delays = [0, 2, 5, 10, AppGroup.MaxDelaySeconds];

    private readonly List<AppRow> _apps;
    private readonly List<ScanEntry> _scan;
    private readonly PluginHost _plugins = new(new PluginStore(DataDir.Default));
    private readonly Dictionary<string, Task<List<PanelItem>>> _choices = [];
    private readonly List<GroupItem> _items;

    public AppGroup Group { get; private set; }
    public bool Deleted { get; private set; }

    public GroupDialog(AppGroup group, List<AppRow> apps, bool isNew)
    {
        InitializeComponent();
        Group = group;
        _items = [.. group.Items];
        _apps = apps;
        _scan = ScanResult.Load(DataDir.Default)?.Apps ?? [];
        Title = isNew ? "New group" : "Edit " + group.Name;
        NameBox.Text = group.Name;
        DeleteButton.Visibility = isNew ? Visibility.Collapsed : Visibility.Visible;
        SourceInitialized += (_, _) => MainWindow.DarkTitleBar(this);
        Loaded += (_, _) => NameBox.Focus();
        ShowItems();
        ShowMatches();
    }

    private void ShowItems()
    {
        Items.Children.Clear();
        if (_items.Count == 0)
            Items.Children.Add(new TextBlock { Text = "No apps yet. Add them below.", Style = (Style)FindResource("Note"), Margin = new Thickness(0, 12, 0, 12) });
        for (var i = 0; i < _items.Count; i++) Items.Children.Add(Row(i));
    }

    private UIElement Row(int index)
    {
        var item = _items[index];
        var app = _apps.Find(a => a.Id == item.AppId);
        var name = app?.Name ?? "An app that is no longer on this PC";
        var panel = new StackPanel { Margin = new Thickness(0, 8, 0, 8) };
        var line = new DockPanel();
        panel.Children.Add(line);

        Button Act(string glyph, string label, bool enabled, Action run)
        {
            var button = new Button { Content = glyph, Style = (Style)FindResource("IconButton"), IsEnabled = enabled, ToolTip = label };
            AutomationProperties.SetName(button, $"{label} {name}");
            button.Click += (_, _) => { run(); ShowItems(); ShowMatches(); };
            DockPanel.SetDock(button, Dock.Right);
            return button;
        }

        void Move(int by) => (_items[index], _items[index + by]) = (_items[index + by], _items[index]);
        line.Children.Add(Act("\uE711", "Remove", true, () => _items.RemoveAt(index)));
        line.Children.Add(Act("\uE74B", "Move down", index < _items.Count - 1, () => Move(1)));
        line.Children.Add(Act("\uE74A", "Move up", index > 0, () => Move(-1)));

        var wait = new ComboBox { Width = 120, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(wait, $"Wait before starting {name}");
        foreach (var seconds in Delays.Append(item.DelaySeconds).Distinct().Order())
        {
            var option = new ComboBoxItem { Content = seconds == 0 ? "No wait" : $"Wait {seconds} s", Tag = seconds };
            wait.Items.Add(option);
            if (seconds == item.DelaySeconds) wait.SelectedItem = option;
        }
        wait.SelectionChanged += (_, _) => _items[index] = _items[index] with { DelaySeconds = (int)((ComboBoxItem)wait.SelectedItem).Tag };
        DockPanel.SetDock(wait, Dock.Right);
        line.Children.Add(wait);

        if (app?.Icon != null) line.Children.Add(new Image { Source = app.Icon, Width = 28, Height = 28, Margin = new Thickness(0, 0, 10, 0) });
        line.Children.Add(new TextBlock
        {
            Text = app is { Shown: false } ? name + " (hidden from the phone, so it is skipped)" : name,
            FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
        });

        if (_scan.Find(a => a.Id == item.AppId) is { } entry) _ = AddChoiceAsync(panel, entry, index, item);
        return panel;
    }

    /// <summary>Asks the app's plugin what can be chosen. Apps without one get no extra line.</summary>
    private async Task AddChoiceAsync(StackPanel row, ScanEntry entry, int index, GroupItem item)
    {
        if (!_choices.TryGetValue(entry.Id, out var asked)) _choices[entry.Id] = asked = ChoicesAsync(entry);
        var choices = await asked;
        if (choices.Count == 0 && item.ActionId == null) return;

        var combo = new ComboBox { Margin = new Thickness(0, 6, 0, 0), Width = 320, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(combo, $"What to choose for {entry.Name}");
        void Add(string? id, string? label, string shown)
        {
            var option = new ComboBoxItem { Content = shown, Tag = (id, label) };
            combo.Items.Add(option);
            if (id == item.ActionId) combo.SelectedItem = option;
        }
        Add(null, null, "Just start it");
        foreach (var choice in choices) Add(choice.Id, choice.Label, choice.Label ?? choice.Id!);
        if (item.ActionId != null && choices.All(c => c.Id != item.ActionId))
            Add(item.ActionId, item.ActionLabel, $"{item.ActionLabel} (no longer offered)");

        var note = new TextBlock
        {
            Text = "The group applies this without asking again on the phone; the app may close and reopen.",
            Style = (Style)FindResource("Note"), FontSize = 12, Margin = new Thickness(0, 4, 0, 0),
            Visibility = item.ActionId == null ? Visibility.Collapsed : Visibility.Visible,
        };
        combo.SelectionChanged += (_, _) =>
        {
            var (id, label) = ((string?, string?))((ComboBoxItem)combo.SelectedItem).Tag;
            _items[index] = _items[index] with { ActionId = id, ActionLabel = label };
            note.Visibility = id == null ? Visibility.Collapsed : Visibility.Visible;
        };
        row.Children.Add(combo);
        row.Children.Add(note);
    }

    private async Task<List<PanelItem>> ChoicesAsync(ScanEntry entry)
    {
        try
        {
            var panel = await Task.Run(() => _plugins.PanelAsync(entry.Id, new PluginApp(entry.Name, entry.ParsingName, entry.Target), 1));
            // A switch would flip on every start, so only choices and buttons can be saved.
            return panel?.Items.Where(i => i.Type is "choice" or "button" && i.Id is { Length: > 0 }).ToList() ?? [];
        }
        catch (Exception e) when (e is PluginException or System.IO.IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void ShowMatches()
    {
        var text = Find.Text.Trim();
        Matches.ItemsSource = _apps
            .Where(a => a.Shown && _items.All(i => i.AppId != a.Id) && a.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        Matches.IsEnabled = Find.IsEnabled = _items.Count < AppGroup.MaxItems;
    }

    private void Add(AppRow? app)
    {
        if (app == null || _items.Count >= AppGroup.MaxItems) return;
        _items.Add(new GroupItem(app.Id));
        Problem.Text = "";
        Find.Text = "";
        ShowItems();
        ShowMatches();
    }

    private void OnFind(object sender, TextChangedEventArgs e) => ShowMatches();
    private void OnPick(object sender, MouseButtonEventArgs e) => Add((e.OriginalSource as FrameworkElement)?.DataContext as AppRow);

    private void OnPickKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Add(Matches.SelectedItem as AppRow);
        e.Handled = true;
    }

    private void OnFindKey(object sender, KeyEventArgs e)
    {
        // Enter adds the best match, so a group can be built from the keyboard.
        if (e.Key != Key.Enter || Find.Text.Trim().Length == 0 || Matches.Items.Count == 0) return;
        Add(Matches.Items[0] as AppRow);
        e.Handled = true;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0) { Problem.Text = "Give the group a name."; return; }
        if (_items.Count == 0) { Problem.Text = "Add at least one app."; return; }
        Group = Group with { Name = name, Items = _items };
        DialogResult = true;
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (!MessageDialog.Show(this, $"Delete {Group.Name}?", "The apps themselves stay as they are.", confirm: true, okText: "Delete")) return;
        Deleted = true;
        DialogResult = true;
    }
}
