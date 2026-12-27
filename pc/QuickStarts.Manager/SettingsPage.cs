using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>Navigation style, startup, remote control.</summary>
public partial class MainWindow
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "QuickStarts";
    private static string ControlPath => Path.Combine(DataDir.Default, "control.flag");
    private static string StylePath => Path.Combine(DataDir.Default, "manager-style.txt");
    private static string BackgroundExe => Path.Combine(AppContext.BaseDirectory, "QuickStarts.exe");

    private void SetUpSettings()
    {
        var floating = File.Exists(StylePath) && File.ReadAllText(StylePath).Trim() == "floating";
        (floating ? UseFloating : UseSidebar).IsChecked = true;

        Control.IsChecked = File.Exists(ControlPath);

        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        Startup.IsChecked = key?.GetValue(RunName) != null;
        var published = File.Exists(BackgroundExe);
        Startup.IsEnabled = published || Startup.IsChecked == true;
        StartupNote.Text = published
            ? "Starts in the tray when you sign in, so your phone can connect without opening anything."
            : "Available in the published build, where the programs sit in one folder.";
        About.Text = $"Version {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}, by {Links.Publisher}\nOn {Environment.MachineName}, port 8770";
        // The largest picture in the icon file, so it stays sharp.
        var icon = BitmapDecoder.Create(new Uri("pack://application:,,,/app.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Logo.Source = icon.Frames.MaxBy(f => f.PixelWidth);
        ProjectPage.Visibility = Links.Repository.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnStyle(object sender, RoutedEventArgs e)
    {
        var floating = UseFloating.IsChecked == true;
        Sidebar.Visibility = floating ? Visibility.Collapsed : Visibility.Visible;
        Bar.Visibility = floating ? Visibility.Visible : Visibility.Collapsed;
        DropHint.Margin = new Thickness(0, 8, 0, floating ? 88 : 16);   // the table stays clear of the bar
        // Drawing on the processor keeps Direct3D out of the process: about 10 MB less, for more CPU while scrolling.
        // Nothing is drawn while the window is idle.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        if (!IsLoaded) return;
        Directory.CreateDirectory(DataDir.Default);
        File.WriteAllText(StylePath, floating ? "floating" : "sidebar");
    }

    private void OnStartup(object sender, RoutedEventArgs e)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (Startup.IsChecked == true) key.SetValue(RunName, $"\"{BackgroundExe}\"");
        else key.DeleteValue(RunName, throwOnMissingValue: false);
    }

    private async void OnRemote(object sender, RoutedEventArgs e)
    {
        await AskAsync(new IpcRequest("pause", Flag: Remote.IsChecked != true));
        await RefreshStatusAsync();
    }

    /// <summary>The background program looks at this file, so no message is needed; it also ends a connection when the file goes.</summary>
    private void OnControl(object sender, RoutedEventArgs e)
    {
        try
        {
            if (Control.IsChecked == true)
            {
                Directory.CreateDirectory(DataDir.Default);
                File.WriteAllText(ControlPath, "allowed");
            }
            else File.Delete(ControlPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Control.IsChecked = File.Exists(ControlPath);
            MessageDialog.Show(this, "Could not change this", "Quick Starts could not write its settings. Check that the data folder can be written to.");
        }
    }

    private void OnGoPair(object sender, RoutedEventArgs e) => Go("Phones");

    private void OnProjectPage(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(Links.Repository) { UseShellExecute = true })?.Dispose();

    private void OnLicences(object sender, RoutedEventArgs e) => MessageDialog.Show(this, "Open-source licences",
        ".NET, ASP.NET Core and WPF: MIT licence, Microsoft and contributors.\n\nQRCoder: MIT licence, Raffael Herrmann and contributors.\n\n" +
        "The MIT licence allows use, copying and distribution if its notice is kept, and gives no warranty.");

    private void OnDataFolder(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(DataDir.Default) { UseShellExecute = true })?.Dispose();
}
