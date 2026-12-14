using System.Windows;
using System.Windows.Controls;

namespace QuickStarts.Manager;

/// <summary>A themed message or confirmation (the system MessageBox stays light in dark mode).</summary>
public static class MessageDialog
{
    /// <returns>True when the main button was pressed.</returns>
    public static bool Show(Window owner, string title, string text, bool confirm = false, string okText = "OK")
    {
        var dialog = new Window
        {
            Title = "Quick Starts", Owner = owner, SizeToContent = SizeToContent.Height, Width = 420, ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = owner.FontFamily, FontSize = 14,
        };
        dialog.SetResourceReference(Control.BackgroundProperty, "Bg");
        dialog.SetResourceReference(Control.ForegroundProperty, "Text");
        dialog.SourceInitialized += (_, _) => MainWindow.DarkTitleBar(dialog);

        var ok = new Button { Content = okText, IsDefault = true, Style = (Style)owner.FindResource("Primary") };
        ok.Click += (_, _) => dialog.DialogResult = true;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        if (confirm) buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 0, 8, 0), Style = (Style)owner.FindResource("Secondary") });
        buttons.Children.Add(ok);

        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(buttons);
        dialog.Content = panel;
        return dialog.ShowDialog() == true;
    }
}
