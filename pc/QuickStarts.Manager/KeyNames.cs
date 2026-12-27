using System.Windows.Input;

namespace QuickStarts.Manager;

/// <summary>Names a WPF key the way the phone protocol does (docs/protocol.md, "Control"); null for keys the PC cannot press.</summary>
internal static class KeyNames
{
    public static string? From(Key key) => key switch
    {
        >= Key.A and <= Key.Z => key.ToString(),
        >= Key.D0 and <= Key.D9 => ((int)(key - Key.D0)).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => ((int)(key - Key.NumPad0)).ToString(),
        >= Key.F1 and <= Key.F12 => key.ToString(),
        Key.Escape => "Esc", Key.Tab => "Tab", Key.Return => "Enter", Key.Back => "Backspace", Key.Space => "Space",
        Key.Delete => "Delete", Key.Insert => "Insert", Key.Left => "Left", Key.Up => "Up", Key.Right => "Right", Key.Down => "Down",
        Key.Home => "Home", Key.End => "End", Key.PageUp => "PageUp", Key.PageDown => "PageDown",
        Key.LeftCtrl or Key.RightCtrl => "Ctrl", Key.LeftAlt or Key.RightAlt => "Alt", Key.LeftShift or Key.RightShift => "Shift",
        Key.LWin or Key.RWin => "Win", Key.PrintScreen => "Print", Key.Apps => "Menu",
        _ => null,
    };
}
