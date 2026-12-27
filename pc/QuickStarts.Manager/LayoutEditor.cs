using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>
/// The grid on which the phone's Control screen is arranged: drag a panel to move it, pull its corner to resize it, or use the
/// keyboard (arrows move, Shift and arrows resize, Delete removes) and the buttons below. Beside it, a drawing of the phone shows
/// what it will look like. Changes are a draft: nothing reaches the phone until Save, and Discard goes back to what was saved.
/// </summary>
public sealed class LayoutEditor : UserControl
{
    private const double CellW = 36, CellH = 36;   // square cells: 6 columns by 16 rows

    private readonly Func<List<string>> _liveKeys;
    private readonly Canvas _canvas = new() { Width = ControlLayoutStore.Columns * CellW, Height = ControlLayoutStore.Rows * CellH };
    private readonly WrapPanel _palette = new() { Orientation = Orientation.Vertical, Width = 140 };
    private readonly Grid _preview = new();
    private readonly TextBlock _selected = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
    private readonly TextBlock _problem = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed, Width = ControlLayoutStore.Columns * CellW + 156 };
    private ControlLayout _layout = ControlLayoutStore.Default();
    private string _id = "pad";
    private ControlLayout _saved = ControlLayoutStore.Default();
    private readonly Border _bar = new() { Visibility = Visibility.Collapsed, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 6, 6, 6), Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBlock _savedNote = new() { FontSize = 12, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
    private readonly System.Windows.Threading.DispatcherTimer _noteTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    // A drag in progress: the panel, what is being changed, where the mouse started, and the panel's cell box before it began.
    private (string Id, bool Resize, Point Start, LayoutPanel Panel)? _drag;

    public LayoutEditor(Func<List<string>> liveKeys)
    {
        _liveKeys = liveKeys;
        Focusable = false;
        IsTabStop = false;
        _problem.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
        _selected.SetResourceReference(TextBlock.ForegroundProperty, "Muted");

        var editorWidth = ControlLayoutStore.Columns * CellW + 16 + 140;
        var tools = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), Width = editorWidth };
        tools.Children.Add(_selected);
        // Each group (its label and buttons) wraps as one unit.
        StackPanel? group = null;
        void Group(string label)
        {
            group = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0) };
            if (label.Length > 0)
            {
                var t = new TextBlock { Text = label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 6) };
                t.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                group.Children.Add(t);
            }
            tools.Children.Add(group);
        }
        void Tool(string text, string name, Action act, double minWidth = 36)
        {
            var b = new Button { Content = text, Style = (Style)FindResource("Secondary"), MinWidth = minWidth, Width = minWidth, Height = 32, ToolTip = name, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(0) };
            AutomationProperties.SetName(b, name);
            b.Click += (_, _) => act();
            group!.Children.Add(b);
        }
        Group("Move");
        Tool("←", "Move left", () => Nudge(-1, 0, false)); Tool("↑", "Move up", () => Nudge(0, -1, false));
        Tool("↓", "Move down", () => Nudge(0, 1, false)); Tool("→", "Move right", () => Nudge(1, 0, false));
        Group("Width");
        Tool("−", "Narrower", () => Nudge(-1, 0, true)); Tool("+", "Wider", () => Nudge(1, 0, true));
        Group("Height");
        Tool("−", "Shorter", () => Nudge(0, -1, true)); Tool("+", "Taller", () => Nudge(0, 1, true));
        Group("");
        Tool("✕", "Remove the selected panel", RemoveSelected);

        var restore = new Button { Content = "Restore the original layout", Style = (Style)FindResource("Secondary"), Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        restore.Click += (_, _) =>
        {
            Apply(ControlLayoutStore.Default());
        };

        var left = new StackPanel();
        var gridRow = new StackPanel { Orientation = Orientation.Horizontal };
        var frame = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Child = _canvas, VerticalAlignment = VerticalAlignment.Top };
        frame.SetResourceReference(Border.BorderBrushProperty, "Line");
        frame.SetResourceReference(Border.BackgroundProperty, "Surface");
        AutomationProperties.SetName(_canvas, "Layout grid, 6 columns");
        gridRow.Children.Add(frame);
        var side = new StackPanel { Margin = new Thickness(16, 0, 0, 0) };
        var notOn = new TextBlock { Text = "Not on the grid", FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
        notOn.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        side.Children.Add(notOn);
        side.Children.Add(_palette);
        gridRow.Children.Add(side);
        _bar.Margin = new Thickness(0, 0, 0, 10);
        _savedNote.Margin = new Thickness(0, 0, 0, 10);
        _bar.Width = ControlLayoutStore.Columns * CellW + 156;   // as wide as the grid and its list, so it never runs under the phone drawing
        left.Children.Add(_bar);   // above the grid, so it is in view whenever the grid is
        left.Children.Add(_savedNote);
        left.Children.Add(gridRow);
        left.Children.Add(tools);
        left.Children.Add(_problem);
        left.Children.Add(restore);

        var phone = new StackPanel { Margin = new Thickness(20, 0, 0, 12), VerticalAlignment = VerticalAlignment.Top };
        var cap = new TextBlock { Text = "Preview of the phone", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
        cap.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        phone.Children.Add(cap);
        var outline = new Border { Width = 196, Height = 420, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(26), Padding = new Thickness(10, 12, 10, 12), Child = _preview };
        outline.SetResourceReference(Border.BorderBrushProperty, "Line");
        outline.SetResourceReference(Border.BackgroundProperty, "Surface");
        AutomationProperties.SetName(_preview, "Preview of the phone's Control screen");
        phone.Children.Add(outline);

        // A WrapPanel: in a narrow window the phone drawing goes under the grid instead of off the edge.
        var root = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        root.Children.Add(left);
        root.Children.Add(phone);
        Content = root;
        _savedNote.SetResourceReference(TextBlock.ForegroundProperty, "Ok");
        _bar.SetResourceReference(Border.BorderBrushProperty, "ControlBorder");
        _bar.SetResourceReference(Border.BackgroundProperty, "Surface");
        var barRow = new DockPanel();
        var save = new Button { Content = "Save", Style = (Style)FindResource("Primary"), Height = 32, Margin = new Thickness(8, 0, 0, 0) };
        var discard = new Button { Content = "Discard", Style = (Style)FindResource("Secondary"), Height = 32 };
        save.Click += (_, _) => Save();
        discard.Click += (_, _) => Discard();
        DockPanel.SetDock(save, Dock.Right); DockPanel.SetDock(discard, Dock.Right);
        barRow.Children.Add(save); barRow.Children.Add(discard);
        barRow.Children.Add(new TextBlock { Text = "You have unsaved layout changes.", VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        _bar.Child = barRow;
        AutomationProperties.SetName(_bar, "Unsaved layout changes");
        _noteTimer.Tick += (_, _) => { _noteTimer.Stop(); _savedNote.Visibility = Visibility.Collapsed; };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control && Dirty) { Save(); e.Handled = true; }
        };
        Reload();
    }

    private static string Fingerprint(ControlLayout l) => string.Join("|", l.Panels.OrderBy(p => p.Id, StringComparer.Ordinal).Select(p => $"{p.Id},{p.X},{p.Y},{p.W},{p.H}"));

    /// <summary>True while the grid holds changes that have not been saved.</summary>
    public bool Dirty => Fingerprint(_layout) != Fingerprint(_saved);

    private void UpdateBar() => _bar.Visibility = Dirty ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Writes the draft; the phone picks it up within a few seconds.</summary>
    public bool Save()
    {
        try { ControlLayoutStore.Save(DataDir.Default, _layout); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _problem.Text = "Quick Starts could not save the layout. Check that its data folder can be written to.";
            _problem.Visibility = Visibility.Visible;
            return false;
        }
        _problem.Visibility = Visibility.Collapsed;
        _saved = _layout;
        UpdateBar();
        _savedNote.Text = "Saved. The phone updates in a few seconds.";
        _savedNote.Visibility = Visibility.Visible;
        _noteTimer.Stop(); _noteTimer.Start();
        return true;
    }

    /// <summary>Throws the draft away and goes back to the saved layout.</summary>
    public void Discard()
    {
        _problem.Visibility = Visibility.Collapsed;
        _layout = _saved;
        if (_layout.Panels.All(p => p.Id != _id)) _id = "pad";
        UpdateBar();
        Render();
    }

    /// <summary>Reads the file again (it may have changed) and draws it.</summary>
    public void Reload()
    {
        if (Dirty) { Render(); return; }   // an unsaved draft is kept
        _layout = _saved = ControlLayoutStore.Load(DataDir.Default);
        if (_layout.Panels.All(p => p.Id != _id)) _id = "pad";
        Render();
    }

    /// <summary>The key bar changed: draw the preview again.</summary>
    public void RefreshKeys() => RenderPreview();

    private Brush Res(string key) => (Brush)FindResource(key);

    private void Apply(ControlLayout? next, bool refocus = false)
    {
        if (next == null)
        {
            _problem.Text = "That does not fit: something would fall off the bottom of the grid. Make room first.";
            _problem.Visibility = Visibility.Visible;
            Render(refocus);
            return;
        }
        _problem.Visibility = Visibility.Collapsed;
        _layout = ControlLayoutStore.Normalize(next);
        UpdateBar();
        Render(refocus);
    }

    private LayoutPanel? Current => _layout.Panels.FirstOrDefault(p => p.Id == _id);

    private void Nudge(int dx, int dy, bool resize, bool refocus = false)
    {
        if (Current is not { } p) return;
        Apply(resize ? ControlLayoutStore.Resize(_layout, p.Id, p.W + dx, p.H + dy) : ControlLayoutStore.Move(_layout, p.Id, p.X + dx, p.Y + dy), refocus);
    }

    private void RemoveSelected()
    {
        if (ControlLayoutStore.Remove(_layout, _id) is { } next) { _id = "pad"; Apply(next); }
    }

    private static string Label(string id) => ControlLayoutStore.Panels[id].Label;

    // ---- drawing ----

    private void Render(bool refocus = false)
    {
        _canvas.Children.Clear();
        var cells = new DrawingBrush(new GeometryDrawing(null, new Pen(Res("Line"), 1) { Brush = Res("Line") }, new RectangleGeometry(new Rect(0, 0, CellW, CellH))))
        {
            TileMode = TileMode.Tile, Viewport = new Rect(0, 0, CellW, CellH), ViewportUnits = BrushMappingMode.Absolute, Opacity = 0.5,
        };
        _canvas.Background = cells;
        Border? focus = null;
        foreach (var p in _layout.Panels)
        {
            var b = PanelBox(p);
            _canvas.Children.Add(b);
            if (p.Id == _id) focus = b;
        }
        if (refocus && focus != null) Dispatcher.BeginInvoke(() => focus.Focus());

        _palette.Children.Clear();
        foreach (var id in ControlLayoutStore.Panels.Keys.Where(id => _layout.Panels.All(p => p.Id != id)))
        {
            var add = new Button { Content = "+  " + Label(id), Style = (Style)FindResource("Secondary"), Height = 32, Margin = new Thickness(0, 0, 0, 6), HorizontalContentAlignment = HorizontalAlignment.Left, MinWidth = 130 };
            AutomationProperties.SetName(add, "Add " + Label(id) + " to the grid");
            var captured = id;
            add.Click += (_, _) => { if (ControlLayoutStore.Add(_layout, captured) is { } next) { _id = captured; Apply(next); } else Apply(null); };
            _palette.Children.Add(add);
        }
        if (_palette.Children.Count == 0)
        {
            var none = new TextBlock { Text = "Everything is on the grid.", TextWrapping = TextWrapping.Wrap, Width = 140 };
            none.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            _palette.Children.Add(none);
        }
        _selected.Text = Current == null ? "" : $"Selected: {Label(_id)}";
        RenderPreview();
    }

    private Border PanelBox(LayoutPanel p)
    {
        var pill = p.Id == "keyboard";
        var b = new Border
        {
            Width = p.W * CellW - 4, Height = p.H * CellH - 4, Tag = p.Id, Focusable = true, Cursor = Cursors.SizeAll,
            CornerRadius = new CornerRadius(pill ? (p.H * CellH - 4) / 2 : 8), BorderThickness = new Thickness(2),
            Background = Res(pill ? "Accent" : p.Id == "pad" ? "Soft" : "Raised"),
            BorderBrush = Res(p.Id == _id ? "Accent" : "ControlBorder"),
        };
        Canvas.SetLeft(b, p.X * CellW + 2);
        Canvas.SetTop(b, p.Y * CellH + 2);
        AutomationProperties.SetName(b, $"{Label(p.Id)} panel, {p.W} by {p.H}");
        b.ToolTip = Label(p.Id);
        var inner = new Grid();
        inner.Children.Add(new TextBlock
        {
            Text = p.W == 1 ? (p.Id == "scroll" ? "⇕" : Label(p.Id)[..1]) : Label(p.Id), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = p.W == 1 ? 16 : 12, FontWeight = FontWeights.SemiBold,
            Foreground = pill ? Brushes.White : Res("Text"), TextTrimming = TextTrimming.CharacterEllipsis, IsHitTestVisible = false,
        });
        var handle = new Border
        {
            Width = 20, Height = 20, Tag = "handle", Visibility = p.Id == _id ? Visibility.Visible : Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.SizeNWSE,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0, 0, 3, 3), BorderBrush = pill ? Brushes.White : Res(p.Id == _id ? "Accent" : "Muted"),
            CornerRadius = new CornerRadius(0, 0, 4, 0), Margin = new Thickness(0, 0, 3, 3),
        };
        inner.Children.Add(handle);
        b.Child = inner;

        b.MouseLeftButtonDown += (_, e) => { Select(p.Id, b); StartDrag(p, false, e, b); };
        handle.MouseLeftButtonDown += (_, e) => { Select(p.Id, b); StartDrag(p, true, e, handle); e.Handled = true; };
        foreach (var el in new UIElement[] { b, handle })
        {
            el.MouseMove += (_, e) => Drag(e, b);
            el.MouseLeftButtonUp += (_, e) => EndDrag(e, el);
        }
        b.GotKeyboardFocus += (_, _) => Select(p.Id, b);
        b.KeyDown += (_, e) =>
        {
            var shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            var (dx, dy) = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => (0, 0) };
            if (dx != 0 || dy != 0) { Nudge(dx, dy, shift, refocus: true); e.Handled = true; }
            else if (e.Key == Key.Delete && p.Id != "pad") { RemoveSelected(); e.Handled = true; }
        };
        return b;
    }

    private void Select(string id, Border box)
    {
        _id = id;
        foreach (Border other in _canvas.Children.OfType<Border>())
        {
            other.BorderBrush = Res((string)other.Tag == id ? "Accent" : "ControlBorder");
            foreach (var h in ((Grid)other.Child).Children.OfType<Border>().Where(x => (string?)x.Tag == "handle"))
                h.Visibility = (string)other.Tag == id ? Visibility.Visible : Visibility.Collapsed;
        }
        _selected.Text = $"Selected: {Label(id)}";
    }

    // ---- dragging: the panel follows the mouse; on release it snaps to the nearest cells ----

    private void StartDrag(LayoutPanel p, bool resize, MouseButtonEventArgs e, UIElement source)
    {
        _drag = (p.Id, resize, e.GetPosition(_canvas), p);
        source.CaptureMouse();
        e.Handled = true;
    }

    private void Drag(MouseEventArgs e, Border box)
    {
        if (_drag is not { } d || d.Id != (string)box.Tag || e.LeftButton != MouseButtonState.Pressed) return;
        var now = e.GetPosition(_canvas);
        if (d.Resize)
        {
            var (minW, minH) = ControlLayoutStore.MinSize(d.Id);
            box.Width = Math.Max(minW * CellW - 4, d.Panel.W * CellW - 4 + (now.X - d.Start.X));
            box.Height = Math.Max(minH * CellH - 4, d.Panel.H * CellH - 4 + (now.Y - d.Start.Y));
        }
        else
        {
            Canvas.SetLeft(box, d.Panel.X * CellW + 2 + (now.X - d.Start.X));
            Canvas.SetTop(box, d.Panel.Y * CellH + 2 + (now.Y - d.Start.Y));
        }
    }

    private void EndDrag(MouseButtonEventArgs e, UIElement source)
    {
        if (_drag is not { } d) return;
        _drag = null;
        source.ReleaseMouseCapture();
        var now = e.GetPosition(_canvas);
        var cx = (int)Math.Round((now.X - d.Start.X) / CellW);
        var cy = (int)Math.Round((now.Y - d.Start.Y) / CellH);
        if (cx == 0 && cy == 0) { Render(); return; }   // a click, not a drag
        Apply(d.Resize
            ? ControlLayoutStore.Resize(_layout, d.Id, d.Panel.W + cx, d.Panel.H + cy)
            : ControlLayoutStore.Move(_layout, d.Id, d.Panel.X + cx, d.Panel.Y + cy));
    }

    // ---- the phone drawn from the same list the phone is sent ----

    private void RenderPreview()
    {
        _preview.Children.Clear();
        _preview.RowDefinitions.Clear();
        _preview.ColumnDefinitions.Clear();
        for (var c = 0; c < ControlLayoutStore.Columns; c++) _preview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var rows = _layout.Panels.Max(p => p.Y + p.H);
        for (var r = 0; r < rows; r++)
        {
            var grows = _layout.Panels.Any(p => p.Id == "pad" && r >= p.Y && r < p.Y + p.H);
            _preview.RowDefinitions.Add(new RowDefinition { Height = grows ? new GridLength(1, GridUnitType.Star) : new GridLength(20) });
        }
        var keys = _liveKeys();
        foreach (var p in _layout.Panels)
        {
            var pill = p.Id == "keyboard";
            var box = new Border
            {
                Margin = new Thickness(2), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(pill ? 13 : 8),
                Background = Res(pill ? "Accent" : "Raised"), BorderBrush = Res("Line"), ClipToBounds = true,
            };
            Grid.SetColumn(box, p.X);
            Grid.SetRow(box, p.Y);
            Grid.SetColumnSpan(box, p.W);
            Grid.SetRowSpan(box, p.H);
            if (p.Id == "keys")
            {
                var strip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
                foreach (var k in keys)
                {
                    var chip = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 2, 5, 2), Margin = new Thickness(0, 0, 4, 0), Background = Res("Soft"), Child = new TextBlock { Text = k, FontSize = 9 } };
                    strip.Children.Add(chip);
                }
                box.Child = strip;
            }
            else
            {
                var label = new TextBlock { Text = Label(p.Id), FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = pill ? Brushes.White : Res("Muted"), TextTrimming = TextTrimming.CharacterEllipsis };
                box.Child = label;
            }
            _preview.Children.Add(box);
        }
    }
}
