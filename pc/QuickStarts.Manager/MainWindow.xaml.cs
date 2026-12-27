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
    private static readonly (string Name, string Glyph)[] Pages = [("Apps", "\uE71D"), ("Control", "\uE8B0"), ("Phones", "\uE8EA"), ("Settings", "\uE713")];

    private static readonly Dictionary<string, (string Title, string Subtitle)> Headers = new()
    {
        ["Apps"] = ("Apps", "What your phone can start and close. Groups start several at once."),
        ["Control"] = ("Control", "Use the phone as a mouse and keyboard, and lay out its screen."),
        ["Phones"] = ("Phones", "Pair a phone, see which phones are paired, and stop them connecting."),
        ["Settings"] = ("Settings", "This PC, plugins, help and about."),
    };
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
        InputBindings.Add(new KeyBinding(new Command(() => { TabApps.IsChecked = true; Go("Apps"); Search.Focus(); }), Key.F, ModifierKeys.Control));

        InputBindings.Add(new KeyBinding(new Command(() => OnSidebarToggle(this, new RoutedEventArgs())), Key.B, ModifierKeys.Control));
        _collapsed = File.Exists(SidebarPath) && File.ReadAllText(SidebarPath).Trim() == "collapsed";
        SetUpSettings();
        Go("Apps");
        SizeChanged += OnWindowSizeChanged;
        ApplySidebar();
        Closing += (_, e) =>
        {
            if (_layoutEditor is not { Dirty: true } editor) return;
            if (MessageDialog.Show(this, "Save the layout changes?", "Choose Save to keep them and send them to the phone. Cancel throws them away.", confirm: true, okText: "Save")) editor.Save();
            else editor.Discard();
        };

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
            if (_running && _devices == 0) Go("Phones");   // nobody paired yet: the pairing code is here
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
        Pair.IsEnabled = Remote.IsEnabled = _running;
        Remote.IsChecked = _running && !_paused;

        var devices = reply?.Devices ?? [];
        _devices = devices.Count;
        var connected = devices.Count(d => d.LastSeen > DateTimeOffset.UtcNow.AddMinutes(-2));
        // One chip says what state the program is in and offers the one thing that fixes or changes it.
        var (text, colour, action) = !_running ? ("Not running", "Danger", "Start it")
            : _paused ? ("Paused", "Muted", "Resume")
            : connected > 0 ? ($"Running, {connected} phone{(connected == 1 ? "" : "s")}", "Ok", "Pause")
            : ("Running, waiting for a phone", "Ok", "Pause");
        StatusText.Text = text;
        StatusAction.Text = action;
        AutomationProperties.SetName(StatusChip, $"{text}. {action}");
        Dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, colour);
        if (reply != null) ShowDevices(devices);
    }

    private async void OnStatus(object sender, RoutedEventArgs e)
    {
        if (!_running) { OnStartBackground(sender, e); return; }
        await AskAsync(new IpcRequest("pause", Flag: !_paused));
        await RefreshStatusAsync();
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

    private static string SidebarPath => Path.Combine(DataDir.Default, "sidebar.txt");
    private bool _collapsed;

    private void OnSettingsTab(object sender, RoutedEventArgs e)
    {
        if (SPc == null) return;   // raised while the window is being built
        SPc.Visibility = STabPc.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SPlugins.Visibility = STabPlugins.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        HelpPage.Visibility = STabHelp.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        SAbout.Visibility = STabAbout.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnControlTab(object sender, RoutedEventArgs e)
    {
        if (LayoutTab == null) return;   // raised while the window is being built
        LayoutTab.Visibility = TabLayout.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        KeysTab.Visibility = TabKeys.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSidebarToggle(object sender, RoutedEventArgs e)
    {
        if (_narrowFold) { _userOpened = true; _narrowFold = false; _collapsed = false; }   // asked for it open in a narrow window
        else _collapsed = !_collapsed;
        try { File.WriteAllText(SidebarPath, _collapsed ? "collapsed" : "open"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        ApplySidebar();
    }

    /// <summary>Folded, the side panel is a narrow rail of icons (each with its name as a tooltip); open, it shows the names.</summary>
    private bool _narrowFold, _userOpened;

    /// <summary>Below 960 px the side panel folds by itself so the page has room; opening it by hand is respected until the window grows again.</summary>
    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width >= 960) _userOpened = false;
        var fold = e.NewSize.Width < 960 && !_userOpened;
        if (fold == _narrowFold) return;
        _narrowFold = fold;
        ApplySidebar();
    }

    private void ApplySidebar()
    {
        var fold = _collapsed || _narrowFold;
        var width = fold ? 64.0 : 220.0;
        if (SystemParameters.ClientAreaAnimation && IsLoaded)
            Sidebar.BeginAnimation(WidthProperty, new System.Windows.Media.Animation.DoubleAnimation(width, TimeSpan.FromMilliseconds(140)) { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } });
        else
        {
            Sidebar.BeginAnimation(WidthProperty, null);
            Sidebar.Width = width;
        }
        SideTitle.Visibility = SideHint.Visibility = fold ? Visibility.Collapsed : Visibility.Visible;
        SidebarToggle.Margin = fold ? new Thickness(14, 0, 0, 0) : new Thickness(2, 0, 8, 0);
        var label = fold ? "Open the side panel (Ctrl+B)" : "Fold the side panel (Ctrl+B)";
        SidebarToggle.ToolTip = label;
        AutomationProperties.SetName(SidebarToggle, label);
        foreach (var button in SideItems.Children.Cast<Button>())
        {
            var row = (StackPanel)button.Content;
            row.Children.OfType<TextBlock>().First(t => t.Name == "Caption").Visibility = fold ? Visibility.Collapsed : Visibility.Visible;
            row.Children.OfType<TextBlock>().First(t => t.Name == "Glyph").Margin = fold ? new Thickness(0) : new Thickness(0, 0, 10, 0);
            button.HorizontalContentAlignment = fold ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            button.Padding = fold ? new Thickness(0) : new Thickness(16, 0, 16, 0);
            button.ToolTip = fold ? (string)button.CommandParameter : null;
        }
    }

    private Button NavButton(string name, string glyph)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Name = "Glyph" });
        row.Children.Add(new TextBlock { Text = name, Name = "Caption", VerticalAlignment = VerticalAlignment.Center });
        var button = new Button { Content = row, CommandParameter = name, Style = (Style)FindResource("Nav"), Margin = new Thickness(0, 2, 0, 2), HorizontalContentAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => Go(name);
        return button;
    }

    private void Go(string page)
    {
        _page = page;
        AppsHome.Visibility = page == "Apps" ? Visibility.Visible : Visibility.Collapsed;
        ControlHome.Visibility = page == "Control" ? Visibility.Visible : Visibility.Collapsed;
        PhonesPage.Visibility = page == "Phones" ? Visibility.Visible : Visibility.Collapsed;
        SettingsHome.Visibility = page == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        PageTitle.Text = Headers[page].Title;
        PageSubtitle.Text = Headers[page].Subtitle;
        ControlSwitchBox.Visibility = page == "Control" ? Visibility.Visible : Visibility.Collapsed;
        AddButton.Visibility = page == "Apps" ? Visibility.Visible : Visibility.Collapsed;
        if (page == "Apps") ShowTab();
        if (page == "Control") { ShowShortcuts(); ShowLayout(); }
        if (page == "Settings") ShowPlugins();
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
