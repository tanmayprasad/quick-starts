using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace QuickStarts.Manager;

/// <summary>
/// Drag a row by its grip to reorder a vertical list. The row follows the mouse and the move is made when it is let go. The grip also
/// takes the keyboard (Up and Down arrows), so reordering never needs a mouse.
/// </summary>
internal static class DragReorder
{
    /// <summary>The grip: two columns of dots that look like a handle. <paramref name="name"/> is what a screen reader says.</summary>
    public static Border Grip(FrameworkElement owner, string name)
    {
        var grip = new Border
        {
            Width = 22, Background = Brushes.Transparent, Cursor = Cursors.SizeAll, Focusable = true, Margin = new Thickness(0, 0, 8, 0),
            Child = new TextBlock { Text = "⋮⋮", FontSize = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            ToolTip = "Drag to move. Up and Down arrows move it when this is focused.",
        };
        ((TextBlock)grip.Child).SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        AutomationProperties.SetName(grip, name);
        // A clear ring when the keyboard is on the grip (a faint fill alone is not enough to see).
        grip.GotKeyboardFocus += (_, _) => { grip.SetResourceReference(Border.BackgroundProperty, "Raised"); grip.SetResourceReference(Border.BorderBrushProperty, "Link"); grip.BorderThickness = new Thickness(2); grip.CornerRadius = new CornerRadius(6); };
        grip.LostKeyboardFocus += (_, _) => { grip.Background = Brushes.Transparent; grip.BorderThickness = new Thickness(0); };
        return grip;
    }

    /// <summary>Makes <paramref name="item"/>, a child of <paramref name="list"/>, movable by <paramref name="grip"/>. <paramref name="moved"/> gets the old and new index, and whether the keyboard did it.</summary>
    public static void Attach(Panel list, FrameworkElement item, UIElement grip, Action<int, int, bool> moved)
    {
        double startY = 0;
        var dragging = false;
        grip.MouseLeftButtonDown += (_, e) =>
        {
            startY = e.GetPosition(list).Y;
            dragging = true;
            grip.CaptureMouse();
            Panel.SetZIndex(item, 10);
            item.Opacity = 0.75;
            e.Handled = true;
        };
        grip.MouseMove += (_, e) =>
        {
            if (!dragging) return;
            var dy = e.GetPosition(list).Y - startY;
            item.RenderTransform = new TranslateTransform(0, dy);
        };
        grip.MouseLeftButtonUp += (_, e) =>
        {
            if (!dragging) return;
            dragging = false;
            grip.ReleaseMouseCapture();
            var from = list.Children.IndexOf(item);
            var dy = e.GetPosition(list).Y - startY;
            item.RenderTransform = null;
            item.Opacity = 1;
            Panel.SetZIndex(item, 0);
            var to = TargetIndex(list, item, from, dy);
            if (to != from) moved(from, to, false);
        };
        grip.LostMouseCapture += (_, _) =>
        {
            if (!dragging) return;
            dragging = false;
            item.RenderTransform = null;
            item.Opacity = 1;
            Panel.SetZIndex(item, 0);
        };
        grip.KeyDown += (_, e) =>
        {
            var from = list.Children.IndexOf(item);
            var to = e.Key == Key.Up ? from - 1 : e.Key == Key.Down ? from + 1 : from;
            if (to == from || to < 0 || to >= list.Children.Count) return;
            e.Handled = true;
            moved(from, to, true);
        };
    }

    /// <summary>Where the dragged row lands: after every other row whose middle it has passed.</summary>
    private static int TargetIndex(Panel list, FrameworkElement item, int from, double dy)
    {
        var top = item.TranslatePoint(new Point(0, 0), list).Y;
        var middle = top + dy + item.ActualHeight / 2;
        var to = 0;
        for (var i = 0; i < list.Children.Count; i++)
        {
            if (i == from || list.Children[i] is not FrameworkElement other) continue;
            var otherMiddle = other.TranslatePoint(new Point(0, 0), list).Y + other.ActualHeight / 2;
            if (otherMiddle < middle) to++;
        }
        return to;
    }
}
