using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using QuickStarts.Core;

namespace QuickStarts.Manager;

public sealed class AppRow(ScanEntry app, bool shown, bool pinned, BitmapImage? icon)
{
    public string Id { get; } = app.Id;
    public string Name { get; } = app.Name;
    public string Source { get; } = app.Kind switch { "custom" => "Added by you", "store" => "Store app", _ => "Desktop app" };
    public bool IsCustom { get; } = app.Kind == "custom";
    public string Initials => Name.Length >= 2 ? Name[..2] : Name;
    public bool Shown { get; set; } = shown;
    public bool Pinned { get; } = pinned;
    public BitmapImage? Icon { get; } = icon;
    public Visibility LetterVisibility => Icon == null ? Visibility.Visible : Visibility.Collapsed;
    public string PinGlyph => Pinned ? "" : "";
    public string PinTip => Pinned ? "Pinned to the top on the phone. Click to unpin." : "Pin to the top on the phone";
    public string PinName => (Pinned ? "Unpin " : "Pin ") + Name;
}

/// <summary>The app list: what was found, what the user hid, pinned or added.</summary>
public partial class MainWindow
{
    private readonly Dictionary<string, BitmapImage?> _icons = [];
    private List<AppRow> _rows = [];
    private string _loaded = "";

    private static string PinPath => Path.Combine(DataDir.Default, "pins.txt");

    private static HashSet<string> ReadPins()
    {
        try { return File.Exists(PinPath) ? [.. File.ReadAllLines(PinPath)] : []; }
        catch (IOException) { return []; }
    }

    /// <summary>Rebuilds the table only when the scan, the user's changes or the pins differ.</summary>
    private void LoadApps()
    {
        var scan = ScanResult.Load(DataDir.Default);
        var user = Customizations.Load(DataDir.Default);
        var pins = ReadPins();
        var key = $"{scan?.Stamp}|{string.Join(',', user.Hidden)}|{string.Join(',', pins)}";
        if (key == _loaded) return;
        _loaded = key;

        _rows = (scan?.Apps ?? []).Select(a => new AppRow(a, !user.Hidden.Contains(a.Id), pins.Contains(a.Id), IconFor(a))).ToList();
        Filter();
    }

    private BitmapImage? IconFor(ScanEntry app)
    {
        if (app.IconHash.Length == 0) return null;
        if (_icons.TryGetValue(app.IconHash, out var known)) return known;
        BitmapImage? image = null;
        try
        {
            image = new BitmapImage();
            image.BeginInit();
            image.StreamSource = new MemoryStream(File.ReadAllBytes(Path.Combine(DataDir.Default, ScanResult.IconFolder, app.Id + ".png")));
            image.DecodePixelWidth = 40;   // decoded small: the table shows 28
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
        }
        catch (Exception e) when (e is IOException or NotSupportedException) { image = null; }
        return _icons[app.IconHash] = image;
    }

    private void Filter()
    {
        if (AppList == null || FilterHidden == null) return;
        FilterAll.Content = $"All  {_rows.Count}";
        FilterCustom.Content = $"Added by you  {_rows.Count(r => r.IsCustom)}";
        FilterHidden.Content = $"Hidden  {_rows.Count(r => !r.Shown)}";

        var text = Search.Text.Trim();
        var shown = _rows.Where(r => r.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                                     && (FilterCustom.IsChecked != true || r.IsCustom)
                                     && (FilterHidden.IsChecked != true || !r.Shown)).ToList();
        AppList.ItemsSource = shown;
        SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        var (title, detail) = _rows.Count == 0 ? ("Finding your apps", "This takes a few seconds the first time.")
            : text.Length > 0 && shown.Count == 0 ? ("No app by that name", "Check the spelling, or add it with “Add custom app”.")
            : shown.Count > 0 ? ("", "")
            : FilterCustom.IsChecked == true ? ("Nothing added yet", "Add a program, folder or website with “Add custom app”.")
            : ("Nothing is hidden", "Switch an app off to keep it from your phone.");
        ListMessage.Visibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        // Animated only while shown: a hidden indeterminate bar would still use the processor.
        var waiting = _rows.Count == 0 && _running;
        Busy.IsIndeterminate = waiting;
        Busy.Visibility = waiting ? Visibility.Visible : Visibility.Collapsed;
        ListMessageTitle.Text = title;
        ListMessageText.Text = detail;
    }

    private void OnSearch(object sender, TextChangedEventArgs e) => Filter();
    private void OnFilter(object sender, RoutedEventArgs e) => Filter();

    private async void OnRescan(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.IsEnabled = false;
        button.Content = "Scanning…";
        try
        {
            File.Delete(Path.Combine(DataDir.Default, ScanResult.FileName));   // forces a fresh scan
            await AskAsync(new IpcRequest("rescan", Flag: true), TimeSpan.FromSeconds(70));
        }
        catch (IOException) { }
        _loaded = "";
        LoadApps();
        button.Content = "Scan again";
        button.IsEnabled = true;
    }

    /// <summary>Saves a change to the list and has it applied.</summary>
    private async void Change(Func<Customizations, Customizations> change)
    {
        change(Customizations.Load(DataDir.Default)).Save(DataDir.Default);
        LoadApps();
        await AskAsync(new IpcRequest("rescan"), TimeSpan.FromSeconds(70));
        LoadApps();
    }

    private static AppRow Row(object sender) => (AppRow)((FrameworkElement)sender).DataContext;

    private void OnShown(object sender, RoutedEventArgs e)
    {
        var row = Row(sender);
        row.Shown = ((CheckBox)sender).IsChecked == true;
        Change(c =>
        {
            c.Hidden.Remove(row.Id);
            if (!row.Shown) c.Hidden.Add(row.Id);
            return c;
        });
    }

    private void OnPin(object sender, RoutedEventArgs e)
    {
        var row = Row(sender);
        var pins = ReadPins();
        if (!pins.Remove(row.Id)) pins.Add(row.Id);
        File.WriteAllLines(PinPath, pins);
        LoadApps();
    }

    /// <summary>Asks Windows for the Start menu's pinned apps and pins the same ones for the phone.</summary>
    private async void OnStartPins(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.IsEnabled = false;
        button.Content = "Reading Start…";
        try
        {
            var file = Path.Combine(Path.GetTempPath(), $"qs-start-{Guid.NewGuid():N}.json");
            string json;
            try
            {
                var start = new System.Diagnostics.ProcessStartInfo("powershell.exe",
                    $"-NoProfile -NonInteractive -Command \"Export-StartLayout -Path '{file}'\"") { UseShellExecute = false, CreateNoWindow = true };
                using var process = System.Diagnostics.Process.Start(start);
                if (process == null || !await Task.Run(() => process.WaitForExit(20000)) || !File.Exists(file))
                {
                    MessageDialog.Show(this, "Could not read Start", "Windows did not give the list of pinned apps. This works on Windows 11; try again, or pin apps with the pin buttons here.");
                    return;
                }
                json = await File.ReadAllTextAsync(file);
            }
            finally { try { File.Delete(file); } catch (IOException) { } }

            var pins = StartPins.Parse(json);
            var found = StartPins.Match(pins, ScanResult.Load(DataDir.Default)?.Apps ?? []);
            var current = ReadPins();
            var added = found.Where(id => !current.Contains(id)).ToList();
            if (pins.Count == 0)
            {
                MessageDialog.Show(this, "Nothing pinned in Start", "Windows reported no pinned apps.");
            }
            else if (added.Count == 0)
            {
                MessageDialog.Show(this, "Already pinned", $"The {found.Count} Start pins that Quick Starts lists are already pinned.");
            }
            else if (MessageDialog.Show(this, "Pin from Start", $"Pin {added.Count} apps that are pinned in Start? {pins.Count - found.Count} Start pins are not in this list (for example links or hidden apps). Your own pins stay.",
                         confirm: true, okText: "Pin them"))
            {
                File.WriteAllLines(PinPath, [.. current, .. added]);
                LoadApps();
            }
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            MessageDialog.Show(this, "Could not read Start", "Windows would not give the list of pinned apps.");
        }
        finally
        {
            button.Content = "Pin from Start";
            button.IsEnabled = true;
        }
    }

    private void OnAdd(object sender, RoutedEventArgs e) => Add("");

    private void Add(string path)
    {
        var name = path.Length == 0 ? "" : Path.GetFileNameWithoutExtension(path.TrimEnd('\\'));
        var dialog = new AppDialog(new CustomApp("c" + Guid.NewGuid().ToString("N")[..15], name, path), custom: true, processName: "", isNew: true,
            automatic: path.Length == 0 ? "" : AppCategories.NameOf(AppCategories.Classify(name, path))) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        var same = Customizations.Load(DataDir.Default).Custom.Find(a =>
            string.Equals(a.Path, dialog.App.Path, StringComparison.OrdinalIgnoreCase) && a.Arguments == dialog.App.Arguments);
        if (same != null && !MessageDialog.Show(this, "Already added", $"“{same.Name}” already opens this. Add it a second time?", confirm: true, okText: "Add anyway")) return;
        Change(c =>
        {
            c.Custom.Add(dialog.App);
            if (dialog.ProcessName.Length > 0) c.ProcessNames[dialog.App.Id] = dialog.ProcessName;
            return WithCategory(WithQuit(c, dialog.App.Id, dialog.Quit), dialog.App.Id, dialog.Category);
        });
    }

    private void OnEdit(object sender, RoutedEventArgs e)
    {
        var row = Row(sender);
        var user = Customizations.Load(DataDir.Default);
        var existing = user.Custom.Find(a => a.Id == row.Id) ?? new CustomApp(row.Id, row.Name, "");
        var entry = ScanResult.Load(DataDir.Default)?.Apps.Find(a => a.Id == row.Id);
        var dialog = new AppDialog(existing, row.IsCustom, user.ProcessNames.GetValueOrDefault(row.Id, ""), isNew: false,
            entry?.Target ?? "", entry != null && QuitRules.Applies(user, row.Id, entry.ParsingName, entry.Target),
            category: user.Category?.GetValueOrDefault(row.Id) ?? "",
            automatic: AppCategories.NameOf(AppCategories.Classify(row.Name, entry?.Target ?? existing.Path, entry?.ParsingName ?? ""))) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        Change(c =>
        {
            var at = c.Custom.FindIndex(a => a.Id == row.Id);
            if (at >= 0 && dialog.Removed) c.Custom.RemoveAt(at);
            else if (at >= 0) c.Custom[at] = dialog.App;
            c.ProcessNames.Remove(row.Id);
            if (!dialog.Removed && dialog.ProcessName.Length > 0) c.ProcessNames[row.Id] = dialog.ProcessName;
            if (dialog.Removed)
            {
                c.Quit?.Remove(row.Id);
                c.Category?.Remove(row.Id);
            }
            return WithCategory(WithQuit(c, row.Id, dialog.Removed ? null : dialog.Quit), row.Id, dialog.Removed ? null : dialog.Category);
        });
    }

    private static Customizations WithQuit(Customizations c, string id, bool? quit)
    {
        if (quit is not { } chosen) return c;
        var all = c.Quit ?? [];
        all[id] = chosen;
        return c with { Quit = all };
    }

    /// <summary>Null leaves it as it is, "" goes back to the automatic guess.</summary>
    private static Customizations WithCategory(Customizations c, string id, string? category)
    {
        if (category is null) return c;
        var all = c.Category ?? [];
        if (category.Length == 0) all.Remove(id); else all[id] = category;
        return c with { Category = all };
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None;
        e.Handled = true;
    }

    protected override void OnDrop(DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files) return;
        if (files[0].EndsWith(".qsplugin", StringComparison.OrdinalIgnoreCase))
        {
            Go("Plugins");
            _ = InstallPluginAsync(files[0]);
            return;
        }
        Go("Apps");
        Add(files[0]);
    }
}
