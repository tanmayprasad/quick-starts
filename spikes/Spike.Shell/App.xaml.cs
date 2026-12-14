using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Spike.Shell;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args.ToList();
        ApplyTheme(args.Contains("--dark") || (!args.Contains("--light") && Personalize("AppsUseLightTheme") == 0));

        var window = new MainWindow();
        window.Show();

        // "--shot <folder>" renders both navigation styles to PNG and exits, so the look can be checked without a person.
        var i = args.IndexOf("--shot");
        if (i >= 0 && i + 1 < args.Count) Dispatcher.InvokeAsync(() => Shoot(window, args[i + 1]), DispatcherPriority.ApplicationIdle);
    }

    private void Shoot(MainWindow window, string folder)
    {
        void Save(string name)
        {
            window.UpdateLayout();
            Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            window.SavePng(Path.Combine(folder, name));
        }
        window.SetFloating(false); Save("sidebar.png");
        window.SetFloating(true); Save("floating.png");
        window.ScrollTo(130); Save("floating-scrolled.png");
        window.Show("Settings"); Save("settings.png");
        Shutdown();
    }

    public static int? Personalize(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue(name) as int?;
    }

    private void ApplyTheme(bool dark)
    {
        void Set(string key, string light, string night) =>
            Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : light));
        Set("Bg", "#F5F6FA", "#101117");
        Set("Surface", "#FFFFFF", "#1A1C25");
        Set("Text", "#1B1D2A", "#E8E9F2");
        Set("Muted", "#565B6E", "#A5A9BD");
        Set("Line", "#DDDFEA", "#333749");
        Set("Accent", "#4F46E5", "#4F46E5");
        Set("Soft", "#E7E7FD", "#2B2C57");
        Set("Glass", "#B8FFFFFF", "#B8242736");
    }
}
