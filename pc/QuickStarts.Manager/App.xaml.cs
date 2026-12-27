using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace QuickStarts.Manager;

public partial class App : Application
{
    public static bool Dark { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        // Follow the Windows setting; QUICKSTARTS_THEME=light|dark overrides it for screenshots.
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        Dark = Environment.GetEnvironmentVariable("QUICKSTARTS_THEME") switch
        {
            "light" => false,
            "dark" => true,
            _ => key?.GetValue("AppsUseLightTheme") is 0,
        };
        ThemeMode = Dark ? ThemeMode.Dark : ThemeMode.Light;   // Windows 11 controls

        // Tokens from docs/design/design-system.md.
        void Set(string name, string light, string night) =>
            Resources[name] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Dark ? night : light));
        Set("Bg", "#F5F6FA", "#101117");
        Set("Surface", "#FFFFFF", "#1A1C25");
        Set("Raised", "#EDEEF6", "#242736");
        Set("Text", "#1B1D2A", "#E8E9F2");
        Set("Muted", "#565B6E", "#A5A9BD");
        Set("Line", "#DDDFEA", "#333749");
        Set("ControlBorder", "#7C8199", "#6B7089");   // edges of controls: 3:1 against the surfaces they sit on
        Set("Accent", "#4F46E5", "#4F46E5");
        Set("Link", "#4338CA", "#A5B4FC");
        Set("Soft", "#E7E7FD", "#2B2C57");
        Set("Ok", "#047857", "#34D399");
        Set("Danger", "#B91C1C", "#FCA5A5");
        Set("Glass", "#B8FFFFFF", "#B8242736");
        base.OnStartup(e);
    }
}
