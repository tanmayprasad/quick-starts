using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>Adds or edits a custom app; for scanned apps only the running program name can be set.</summary>
public partial class AppDialog : Window
{
    private readonly bool _custom;
    public CustomApp App { get; private set; }
    public string ProcessName { get; private set; } = "";
    public bool Removed { get; private set; }
    /// <summary>Null when the box was left as it was found.</summary>
    public bool? Quit { get; private set; }
    private readonly bool _quit;

    /// <summary>The category chosen here: null when left as found, "" for automatic.</summary>
    public string? Category { get; private set; }
    private readonly string _category;

    public AppDialog(CustomApp app, bool custom, string processName, bool isNew, string target = "", bool quit = false,
        string category = "", string automatic = "")
    {
        InitializeComponent();
        App = app;
        _custom = custom;
        Title = !custom ? app.Name : isNew ? "Add custom app" : "Edit " + app.Name;
        CustomFields.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        RemoveButton.Visibility = custom && !isNew ? Visibility.Visible : Visibility.Collapsed;
        SourceInitialized += (_, _) => MainWindow.DarkTitleBar(this);
        NameBox.Text = app.Name;
        PathBox.Text = app.Path;
        ArgumentsBox.Text = app.Arguments;
        WorkBox.Text = app.WorkingDirectory;
        ProcessBox.Text = processName;
        _category = category;
        CategoryBox.Items.Add(new ComboBoxItem { Content = automatic.Length > 0 ? $"Automatic ({automatic})" : "Automatic", Tag = "" });
        foreach (var (id, name) in AppCategories.All) CategoryBox.Items.Add(new ComboBoxItem { Content = name, Tag = id });
        CategoryBox.SelectedIndex = Math.Max(0, AppCategories.All.ToList().FindIndex(c => c.Id == category) + 1);
        QuitBox.IsChecked = _quit = quit;
        // Scanned apps that are not programs (Store apps, links) cannot be quit.
        QuitBox.Visibility = QuitNote.Visibility = custom || QuitRules.CanQuit(target) ? Visibility.Visible : Visibility.Collapsed;
        LaunchFields.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        // Open when something is already set there, and for scanned apps, where it is all there is to edit.
        Advanced.IsExpanded = !custom || app.Arguments.Length > 0 || app.WorkingDirectory.Length > 0 || processName.Length > 0 || quit;
    }

    private void OnFile(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose what to open", DereferenceLinks = false };
        if (picker.ShowDialog(this) != true) return;
        PathBox.Text = picker.FileName;
        if (NameBox.Text.Length == 0) NameBox.Text = System.IO.Path.GetFileNameWithoutExtension(picker.FileName);
    }

    private void OnFolder(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = "Choose a folder to open" };
        if (picker.ShowDialog(this) != true) return;
        PathBox.Text = picker.FolderName;
        if (NameBox.Text.Length == 0) NameBox.Text = picker.FolderName.TrimEnd('\\').Split('\\')[^1];
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var path = PathBox.Text.Trim().Trim('"');
        if (_custom)
        {
            if (Customizations.Check(NameBox.Text.Trim(), path) is { } problem) { Problem.Text = problem; return; }
            App = App with { Name = NameBox.Text.Trim(), Path = path, Arguments = ArgumentsBox.Text.Trim(), WorkingDirectory = WorkBox.Text.Trim() };
        }
        ProcessName = ProcessBox.Text.Trim();
        Quit = QuitBox.IsChecked == true == _quit ? null : QuitBox.IsChecked == true;
        var chosen = (string)((ComboBoxItem)CategoryBox.SelectedItem).Tag;
        Category = chosen == _category ? null : chosen;
        DialogResult = true;
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        Removed = true;
        DialogResult = true;
    }
}
