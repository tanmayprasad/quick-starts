using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>
/// The window holds no state of its own: it reads the files the background program writes and asks it over a pipe.
/// It refreshes when a file changes, or while the page that needs live data is on screen.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly (string Name, string Glyph)[] Pages = [("Apps", "\uE71D"), ("Groups", "\uF168"), ("Phones", "\uE8EA"), ("Plugins", "\uEA86"), ("Settings", "\uE713"), ("Help", "\uE897")];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly FileSystemWatcher _files;
    private string _page = "Apps";
    private bool _running, _paused;
    private int _tick;
    private int _devices;

    public MainWindow()
    {
        InitializeComponent();
        Directory.CreateDirectory(DataDir.Default);
        Bar.Source = Page;

        for (var i = 0; i < Pages.Length; i++)
        {
            var (name, glyph) = Pages[i];
            SideItems.Children.Add(NavButton(name, glyph));
            BarItems.Children.Add(NavButton(name, glyph));
            InputBindings.Add(new KeyBinding(new Command(() => Go(name)), Key.D1 + i, ModifierKeys.Control));
        }
        InputBindings.Add(new KeyBinding(new Command(() => { Go("Apps"); Search.Focus(); }), Key.F, ModifierKeys.Control));

        SetUpSettings();
        Go("Apps");

        _files = new FileSystemWatcher(DataDir.Default) { EnableRaisingEvents = true };
        FileSystemEventHandler changed = (_, _) => Dispatcher.BeginInvoke(LoadApps);
        _files.Changed += changed;
        _files.Created += changed;
        _files.Renamed += (_, _) => Dispatcher.BeginInvoke(LoadApps);

        _timer.Tick += async (_, _) => await TickAsync();
        SourceInitialized += (_, _) => DarkTitleBar(this);
        StateChanged += (_, _) => UpdateTimer();
        Activated += async (_, _) => await RefreshStatusAsync();
        Closed += (_, _) => _files.Dispose();
        Loaded += async (_, _) =>
        {
            LoadApps();
            await RefreshStatusAsync();
            if (_running && _devices == 0) Go("Help");   // nobody paired yet: say how
            if (_running) await AskAsync(new IpcRequest("rescan"), TimeSpan.FromSeconds(70));   // picks up newly installed apps
            LoadApps();
        };
    }

    // ---- background program ----

    private static async Task<IpcReply?> AskAsync(IpcRequest request, TimeSpan? wait = null)
    {
        try
        {
            await using var pipe = new NamedPipeClientStream(".", Ipc.AdminPipe, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var timeout = new CancellationTokenSource(wait ?? TimeSpan.FromSeconds(3));
            await pipe.ConnectAsync(timeout.Token);
            await Ipc.WriteAsync(pipe, request, Json.Default.IpcRequest, timeout.Token);
            return await Ipc.ReadAsync(pipe, Json.Default.IpcReply, timeout.Token);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or TimeoutException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    private async Task RefreshStatusAsync()
    {
        var reply = await AskAsync(new IpcRequest("devices"));
        _running = reply != null;
        _paused = reply?.Paused == true;
        NotRunning.Visibility = _running ? Visibility.Collapsed : Visibility.Visible;
        Pair.IsEnabled = Remote.IsEnabled = _running;
        Remote.IsChecked = _running && !_paused;

        var devices = reply?.Devices ?? [];
        _devices = devices.Count;
        var connected = devices.Count(d => d.LastSeen > DateTimeOffset.UtcNow.AddMinutes(-2));
        var (text, colour) = !_running ? ("Not running", "Danger")
            : _paused ? ("Remote control paused", "Muted")
            : connected > 0 ? ($"{connected} phone{(connected == 1 ? "" : "s")} connected", "Ok")
            : ("Waiting for a phone", "Muted");
        Connection.Text = text;
        Dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, colour);
        if (reply != null) ShowDevices(devices);
    }

    private void OnStartBackground(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(BackgroundExe))
        {
            MessageDialog.Show(this, "Cannot start it from here", "QuickStarts.exe is not in the same folder as this window. Use the published build.");
            return;
        }
        Process.Start(new ProcessStartInfo(BackgroundExe) { UseShellExecute = true })?.Dispose();
        _ = Task.Delay(1500).ContinueWith(_ => Dispatcher.InvokeAsync(RefreshStatusAsync));
    }

    // ---- pages ----

    private Button NavButton(string name, string glyph)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = name });
        var button = new Button { Content = row, CommandParameter = name, Style = (Style)FindResource("Nav"), Margin = new Thickness(0, 2, 0, 2), HorizontalContentAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => Go(name);
        return button;
    }

    private void Go(string page)
    {
        _page = page;
        AppsPage.Visibility = page == "Apps" ? Visibility.Visible : Visibility.Collapsed;
        GroupsPage.Visibility = page == "Groups" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "Groups") ShowGroups();
        PhonesPage.Visibility = page == "Phones" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        HelpPage.Visibility = page == "Help" ? Visibility.Visible : Visibility.Collapsed;
        PluginsPage.Visibility = page == "Plugins" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "Plugins") ShowPlugins();
        foreach (var button in SideItems.Children.Cast<Button>().Concat(BarItems.Children.Cast<Button>()))
            button.Tag = (string)button.CommandParameter == page ? "on" : null;
        if (page != "Phones") HideCode("Open Quick Starts on your phone, then show the code here and scan it.");
        UpdateTimer();
        if (IsLoaded) _ = RefreshStatusAsync();
    }

    /// <summary>Only the Phones page shows live data; elsewhere the window does nothing until something happens.</summary>
    private void UpdateTimer() => _timer.IsEnabled = _page == "Phones" && WindowState != WindowState.Minimized;

    private async Task TickAsync()
    {
        TickCode();
        if (++_tick % 3 == 0) await RefreshStatusAsync();
    }

    /// <summary>Dark title bar in dark mode (Windows 10 20H1 and later; ignored elsewhere).</summary>
    internal static void DarkTitleBar(Window window)
    {
        var dark = App.Dark ? 1 : 0;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref dark, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    private sealed class Command(Action run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => run();
    }
}
