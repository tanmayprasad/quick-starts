using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using QuickStarts.Core;
using QuickStarts.Core.Plugins;

namespace QuickStarts.Manager;

/// <summary>Install, switch off and remove plugins. Only possible here, never from the phone.</summary>
public partial class MainWindow
{
    private static PluginStore Plugins => new(DataDir.Default);

    private void ShowPlugins()
    {
        PluginList.Children.Clear();
        var installed = Plugins.List();
        NoPlugins.Visibility = installed.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var plugin in installed) PluginList.Children.Add(PluginCard(plugin));
    }

    private UIElement PluginCard(PluginInfo plugin)
    {
        var m = plugin.Manifest;
        var card = new Border { Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 0, 12) };
        var panel = new StackPanel();
        card.Child = panel;

        var top = new DockPanel();
        var enabled = new CheckBox { Style = (Style)FindResource("Switch"), IsChecked = plugin.Enabled && plugin.Intact, IsEnabled = plugin.Intact };
        AutomationProperties.SetName(enabled, $"Use {m.Name}");
        enabled.Click += async (_, _) =>
        {
            Plugins.SetEnabled(m.Id, enabled.IsChecked == true);
            await AskAsync(new IpcRequest("rescan"), TimeSpan.FromSeconds(70));
        };
        DockPanel.SetDock(enabled, Dock.Right);
        top.Children.Add(enabled);
        var title = new StackPanel();
        title.Children.Add(new TextBlock { Text = m.Name, Style = (Style)FindResource("CardTitle") });
        title.Children.Add(new TextBlock { Text = $"Version {m.Version} by {m.Publisher}", Style = (Style)FindResource("Note") });
        top.Children.Add(title);
        panel.Children.Add(top);

        if (!plugin.Intact)
        {
            var warning = new TextBlock { Text = "Its files changed since you installed it, so it is not used. Install it again to trust it.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
            warning.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
            panel.Children.Add(warning);
        }
        foreach (var permission in m.Permissions ?? [])
            panel.Children.Add(new TextBlock { Text = "• " + permission, Style = (Style)FindResource("Note"), Margin = new Thickness(0, 4, 0, 0) });

        var remove = new Button { Content = "Remove", Style = (Style)FindResource("DangerButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
        AutomationProperties.SetName(remove, $"Remove {m.Name}");
        remove.Click += async (_, _) =>
        {
            if (!MessageDialog.Show(this, $"Remove {m.Name}?", "Its files are deleted from this PC.", confirm: true, okText: "Remove")) return;
            try { Plugins.Remove(m.Id); }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { MessageDialog.Show(this, "Not removed", e.Message); }
            ShowPlugins();
            await AskAsync(new IpcRequest("rescan"), TimeSpan.FromSeconds(70));
        };
        panel.Children.Add(remove);
        return card;
    }

    private async void OnInstallPlugin(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Choose a plugin", Filter = "Quick Starts plugin (*.qsplugin)|*.qsplugin" };
        if (picker.ShowDialog(this) != true) return;
        await InstallPluginAsync(picker.FileName);
    }

    private async Task InstallPluginAsync(string package)
    {
        var (manifest, problem) = PluginStore.Inspect(package);
        if (manifest == null) { MessageDialog.Show(this, "Cannot install", problem!); return; }

        // A plugin is a program: say so, and who claims to have made it.
        var can = string.Join('\n', (manifest.Permissions ?? []).Select(p => "• " + p));
        if (!MessageDialog.Show(this, $"Install {manifest.Name}?",
                $"Publisher (as the plugin states it): {manifest.Publisher}\n\nIt says it will:\n{can}\n\n" +
                "A plugin is a program that runs with your rights. Windows does not limit it to that list, so install only plugins you trust.",
                confirm: true, okText: "Install")) return;

        if (Plugins.Install(package) is { } failed) MessageDialog.Show(this, "Cannot install", failed);
        ShowPlugins();
        await AskAsync(new IpcRequest("rescan"), TimeSpan.FromSeconds(70));
    }
}
