using System.Windows;
using System.Windows.Controls;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>Search every key and shortcut the PC can press, pick one or several, and add them to the bar.</summary>
public partial class KeyPickerDialog : Window
{
    private sealed record Row(ShortcutDef Def, bool InBar)
    {
        public string Label => Def.Label;
        public string Keys => string.Join("+", Def.Keys);
        public string Note => InBar ? "in the bar" : "";

        /// <summary>The heading it is listed under: shortcuts (several keys, or steps) first, then single keys.</summary>
        public string Group => Kind == "shortcut" ? "Shortcuts" : "Keys";

        public string Kind => Def.Steps != null || Def.Keys.Count > 1 ? "shortcut"
            : Def.Keys[0].Length == 1 ? "letters"
            : Def.Keys[0].Length >= 2 && Def.Keys[0][0] is 'f' or 'F' && int.TryParse(Def.Keys[0].AsSpan(1), out _) ? "function" : "other";
    }

    private readonly List<ShortcutDef> _all = ShortcutStore.Searchable();
    private readonly HashSet<string> _inBar;

    /// <summary>The items picked, to add to the bar (one already there is only switched on).</summary>
    public List<ShortcutDef> Picked { get; } = [];

    public KeyPickerDialog(IEnumerable<ShortcutDef> current)
    {
        _inBar = current.Select(c => string.Join("+", c.Keys)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        InitializeComponent();
        SourceInitialized += (_, _) => MainWindow.DarkTitleBar(this);
        Loaded += (_, _) => Query.Focus();
        Fill();
    }

    private void Fill()
    {
        var matches = ShortcutStore.Search(_all, Query.Text)
            .Select(d => new Row(d, d.Steps == null && _inBar.Contains(string.Join("+", d.Keys)))).ToList();
        // The chips show how many of the matches fall in each kind.
        void Chip(RadioButton chip, string text, string kind) => chip.Content = $"{text}  {matches.Count(r => kind == "all" || r.Kind == kind)}";
        Chip(KindAll, "All", "all"); Chip(KindShortcuts, "Shortcuts", "shortcut"); Chip(KindLetters, "Letters and numbers", "letters");
        Chip(KindFunction, "Function keys", "function"); Chip(KindOther, "Other keys", "other");
        var kindWanted = KindShortcuts.IsChecked == true ? "shortcut" : KindLetters.IsChecked == true ? "letters" : KindFunction.IsChecked == true ? "function" : KindOther.IsChecked == true ? "other" : "all";
        var rows = matches.Where(r => kindWanted == "all" || r.Kind == kindWanted).OrderBy(r => r.Group == "Shortcuts" ? 0 : 1).ToList();
        var view = new System.Windows.Data.ListCollectionView(rows);
        view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription("Group"));
        Results.ItemsSource = view;
        var found = rows;
        Hint.Visibility = Query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearQuery.Visibility = Query.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Count.Text = found.Count == 0 ? "Nothing matches. Try another word, or a key such as f5." : $"{found.Count} match{(found.Count == 1 ? "" : "es")}. Select one or more, then Add.";
        if (found.Count > 0 && Query.Text.Length > 0) Results.SelectedIndex = 0;
        OnSelection(this, null!);
    }

    private void OnKind(object sender, RoutedEventArgs e)
    {
        if (Results != null) Fill();
    }

    private void OnClearQuery(object sender, RoutedEventArgs e)
    {
        Query.Clear();
        Query.Focus();
    }

    private void OnQuery(object sender, TextChangedEventArgs e)
    {
        if (Results != null) Fill();
    }

    private void OnSelection(object sender, SelectionChangedEventArgs e)
    {
        if (AddButton == null) return;
        var n = Results.SelectedItems.Count;
        AddButton.IsEnabled = n > 0;
        AddButton.Content = n > 1 ? $"Add {n}" : "Add";
    }

    private void OnDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Results.SelectedItem != null) OnAdd(sender, e);
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        Picked.AddRange(Results.SelectedItems.Cast<Row>().Select(r => r.Def with { Show = true }));
        if (Picked.Count == 0) return;
        DialogResult = true;
    }
}
