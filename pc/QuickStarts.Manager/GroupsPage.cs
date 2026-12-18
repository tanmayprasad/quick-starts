using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>Apps the phone starts or closes together. The background program reads the file on each request.</summary>
public partial class MainWindow
{
    private void ShowGroups()
    {
        GroupList.Children.Clear();
        var groups = AppGroup.Load(DataDir.Default);
        NoGroups.Visibility = groups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var group in groups) GroupList.Children.Add(GroupCard(group));
    }

    private UIElement GroupCard(AppGroup group)
    {
        var card = new Border { Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 0, 12) };
        var row = new DockPanel();
        card.Child = row;

        var edit = new Button { Content = "Edit", Style = (Style)FindResource("Secondary"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        AutomationProperties.SetName(edit, $"Edit {group.Name}");
        edit.Click += (_, _) => EditGroup(group, isNew: false);
        DockPanel.SetDock(edit, Dock.Right);
        row.Children.Add(edit);

        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = group.Name, Style = (Style)FindResource("CardTitle") });
        var apps = group.Items.Select(i =>
        {
            var name = _rows.Find(a => a.Id == i.AppId)?.Name ?? "missing app";
            return i.ActionLabel is { } choice ? $"{name} ({choice})" : name;
        });
        text.Children.Add(new TextBlock { Text = string.Join("  →  ", apps), Style = (Style)FindResource("Note") });
        row.Children.Add(text);
        return card;
    }

    private void OnNewGroup(object sender, RoutedEventArgs e) =>
        EditGroup(new AppGroup("g" + Guid.NewGuid().ToString("N")[..15], "", []), isNew: true);

    private void EditGroup(AppGroup group, bool isNew)
    {
        var dialog = new GroupDialog(group, _rows, isNew) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        var groups = AppGroup.Load(DataDir.Default);
        var at = groups.FindIndex(g => g.Id == group.Id);
        if (dialog.Deleted) { if (at >= 0) groups.RemoveAt(at); }
        else if (at >= 0) groups[at] = dialog.Group;
        else groups.Add(dialog.Group);
        AppGroup.Save(DataDir.Default, groups);
        ShowGroups();
    }
}
