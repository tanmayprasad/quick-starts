using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace QuickStarts.Manager;

/// <summary>
/// A rounded floating surface that blurs whatever <see cref="Source"/> shows underneath it, with a tint and a soft
/// shadow. WPF has no backdrop filter, so it paints a blurred VisualBrush of the source behind the content.
/// <see cref="Source"/> must be a sibling branch of this element (never an ancestor) and must paint a background.
/// Colours come from the resources "Surface", "Glass" (a translucent surface) and "Line".
/// </summary>
public sealed class FrostedSurface : Grid
{
    private const double Bleed = 28;   // blur past the edges so they do not fade

    private readonly Border _base = new();
    private readonly Canvas _frost = new();
    private readonly Rectangle _blur = new() { Effect = new BlurEffect { Radius = Bleed } };
    private readonly Border _tint = new() { BorderThickness = new Thickness(1) };
    private readonly ContentPresenter _presenter = new();
    private Rect _last = Rect.Empty;

    public static readonly DependencyProperty SourceProperty =
        DependencyProperty.Register(nameof(Source), typeof(FrameworkElement), typeof(FrostedSurface));

    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.Register(nameof(Content), typeof(object), typeof(FrostedSurface),
            new PropertyMetadata(null, (d, e) => ((FrostedSurface)d)._presenter.Content = e.NewValue));

    public FrameworkElement? Source { get => (FrameworkElement?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public object? Content { get => GetValue(ContentProperty); set => SetValue(ContentProperty, value); }
    public double CornerRadius { get; set; } = 28;

    public FrostedSurface()
    {
        _base.Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = 0.25 };
        _base.SetResourceReference(Border.BackgroundProperty, "Surface");
        _tint.SetResourceReference(Border.BorderBrushProperty, "Line");
        _frost.Children.Add(_blur);
        Children.Add(_base);
        Children.Add(_frost);
        Children.Add(_tint);
        Children.Add(_presenter);
        // LayoutUpdated covers resizing, moving and first show; Place() returns early when nothing changed.
        LayoutUpdated += (_, _) => Place();
    }

    /// <summary>False when the user turned transparency off or uses high contrast.</summary>
    public static bool TransparencyAllowed
    {
        get
        {
            if (SystemParameters.HighContrast) return false;
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("EnableTransparency") is not 0;
        }
    }

    private void Place()
    {
        if (ActualWidth == 0 || !IsVisible) return;
        var glass = TransparencyAllowed && Source is { IsVisible: true };
        var area = glass
            ? new Rect(TranslatePoint(new Point(-Bleed, -Bleed), Source), new Size(ActualWidth + 2 * Bleed, ActualHeight + 2 * Bleed))
            : new Rect(0, 0, ActualWidth, ActualHeight);
        if (area == _last) return;   // also stops LayoutUpdated from looping
        _last = area;

        var radius = new CornerRadius(CornerRadius);
        _base.CornerRadius = radius;
        _tint.CornerRadius = radius;
        _frost.Visibility = glass ? Visibility.Visible : Visibility.Collapsed;
        _tint.SetResourceReference(Border.BackgroundProperty, glass ? "Glass" : "Surface");
        if (!glass) return;

        _blur.Width = area.Width;
        _blur.Height = area.Height;
        Canvas.SetLeft(_blur, -Bleed);
        Canvas.SetTop(_blur, -Bleed);
        _blur.Fill = new VisualBrush(Source) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area, Stretch = Stretch.Fill };
        _frost.Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), CornerRadius, CornerRadius);
    }
}
