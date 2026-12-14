using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Spike.Shell;

/// <summary>Prototype of the manager window: standard sidebar (default) or an optional floating pill bar.</summary>
public partial class MainWindow : Window
{
    private static readonly (string Name, string Glyph)[] Pages =
        [("Apps", ""), ("Groups", ""), ("Phones", ""), ("Security", ""), ("Settings", "")];

    // Invented sample data.
    private static readonly string[] Apps =
        ["Atlas Browser", "Beacon Mail", "Canvas Paint", "Code Desk", "Drift Music", "Ember Games", "Folder Hub", "Gale Chat",
         "Harbor Notes", "Ink Writer", "Jade Sheets", "Kite Video", "Lumen Photos", "Mosaic Calc", "Nimbus Cloud", "Orbit Maps",
         "Prism Editor", "Quill Reader", "River Radio", "Summit Tasks", "Tide Weather", "Umber Books", "Vale Camera", "Wren Timer"];

    private static readonly string[] Colours = ["#2563EB", "#B45309", "#BE185D", "#0F766E", "#7C3AED", "#B91C1C", "#047857", "#4338CA"];

    private bool _floating;
    private string _page = "Apps";

    public MainWindow()
    {
        InitializeComponent();
        foreach (var (name, glyph) in Pages)
        {
            SideItems.Children.Add(NavButton(name, glyph));
            PillItems.Children.Add(NavButton(name, glyph));
        }
        PillItems.VerticalAlignment = VerticalAlignment.Center;
        for (var i = 0; i < Pages.Length; i++)
        {
            var name = Pages[i].Name;
            InputBindings.Add(new KeyBinding(new Command(() => Show(name)), Key.D1 + i, ModifierKeys.Control));
        }
        SizeChanged += (_, _) => Dispatcher.InvokeAsync(PlaceFrost);
        Floating.SizeChanged += (_, _) => PlaceFrost();
        SetFloating(false);
        Show("Apps");
    }

    public void SetFloating(bool on)
    {
        _floating = on;
        Sidebar.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        Floating.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Body.Margin = new Thickness(32, 28, 32, on ? 100 : 28);   // the last row can scroll clear of the bar

        // Solid when the user has turned transparency off or uses high contrast.
        var glass = on && !SystemParameters.HighContrast && App.Personalize("EnableTransparency") != 0;
        Frost.Visibility = glass ? Visibility.Visible : Visibility.Collapsed;
        Tint.SetResourceReference(Border.BackgroundProperty, glass ? "Glass" : "Surface");
        Show(_page);
        UpdateLayout();
        PlaceFrost();
    }

    public void ScrollTo(double offset) => Scroller.ScrollToVerticalOffset(offset);

    /// <summary>Points the blur at the part of the page that lies under the pill, with a margin so the edges do not fade.</summary>
    private void PlaceFrost()
    {
        if (!_floating || Pill.ActualWidth == 0 || !Page.IsVisible) return;
        const double bleed = 28;
        var origin = Pill.TranslatePoint(new Point(-bleed, -bleed), Page);
        var area = new Rect(origin, new Size(Pill.ActualWidth + 2 * bleed, Pill.ActualHeight + 2 * bleed));
        Blur.Width = area.Width;
        Blur.Height = area.Height;
        Canvas.SetLeft(Blur, -bleed);
        Canvas.SetTop(Blur, -bleed);
        Blur.Fill = new VisualBrush(Page) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area, Stretch = Stretch.Fill };
        Frost.Clip = new RectangleGeometry(new Rect(0, 0, Pill.ActualWidth, Pill.ActualHeight), 28, 28);
    }

    public void Show(string page)
    {
        _page = page;
        Heading.Text = page;
        foreach (Button b in SideItems.Children.Cast<Button>().Concat(PillItems.Children.Cast<Button>()))
            b.Tag = (string)b.CommandParameter == page ? "on" : null;
        Host.Content = page switch
        {
            "Apps" => AppsPage(),
            "Settings" => SettingsPage(),
            _ => Muted($"{page} arrives in a later sprint."),
        };
        Scroller.ScrollToTop();
    }

    private Button NavButton(string name, string glyph)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = name });
        var button = new Button { Content = row, CommandParameter = name, Style = (Style)FindResource("Nav"), Margin = new Thickness(0, 2, 0, 2) };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => Show(name);
        return button;
    }

    private UIElement AppsPage()
    {
        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(-6) };
        for (var i = 0; i < Apps.Length; i++)
        {
            var row = new DockPanel();
            var icon = new Border
            {
                Width = 40, Height = 40, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 12, 0),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Colours[i % Colours.Length])),
                Child = new TextBlock { Text = Apps[i][..2], Foreground = Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            DockPanel.SetDock(icon, Dock.Left);
            var shown = new CheckBox { IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(shown, $"Show {Apps[i]} on phone");
            DockPanel.SetDock(shown, Dock.Right);
            row.Children.Add(icon);
            row.Children.Add(shown);
            row.Children.Add(new TextBlock { Text = Apps[i], FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            grid.Children.Add(Card(row, new Thickness(6)));
        }
        return grid;
    }

    private UIElement SettingsPage()
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = "Navigation style", FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) });
        var choices = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (text, floating) in new[] { ("Sidebar (default)", false), ("Floating bar", true) })
        {
            var button = new Button { Content = text, Style = (Style)FindResource("Nav"), Margin = new Thickness(0, 0, 12, 0), Tag = _floating == floating ? "on" : null };
            button.SetResourceReference(BorderBrushProperty, "Line");
            button.Click += (_, _) => SetFloating(floating);
            choices.Children.Add(button);
        }
        panel.Children.Add(choices);
        var note = Muted("The floating bar turns solid when Windows transparency effects are off or high contrast is on.");
        note.Margin = new Thickness(0, 12, 0, 0);
        panel.Children.Add(note);
        return panel;
    }

    private static Border Card(UIElement child, Thickness margin)
    {
        var card = new Border { Child = child, Margin = margin, Padding = new Thickness(14), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "Line");
        return card;
    }

    private static TextBlock Muted(string text)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return block;
    }

    public void SavePng(string path)
    {
        var root = (FrameworkElement)Content;
        var size = new Size(root.ActualWidth, root.ActualHeight);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Background, null, new Rect(size));
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(size));
        }
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private sealed class Command(Action run) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => run();
    }
}
