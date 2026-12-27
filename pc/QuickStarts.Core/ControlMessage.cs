using System.Text.Json;

namespace QuickStarts.Core;

/// <summary>What the phone may ask the PC's mouse and keyboard to do. See docs/protocol.md, "Control".</summary>
public abstract record ControlCommand;

public sealed record HelloCommand(int Version) : ControlCommand;
public sealed record MoveCommand(int X, int Y) : ControlCommand;
public sealed record ButtonCommand(MouseButton Button, bool Down) : ControlCommand;
public sealed record ScrollCommand(int X, int Y) : ControlCommand;
public sealed record KeyCommand(string Key, bool Down) : ControlCommand;
public sealed record TextCommand(string Text) : ControlCommand;
public sealed record ShortcutCommand(IReadOnlyList<string> Keys) : ControlCommand;
public sealed record PingCommand : ControlCommand;

public enum MouseButton { Left, Right, Middle }

/// <summary>Turns one text frame into a command, refusing anything outside the limits. Pure, so it is tested without Windows.</summary>
public static class ControlParser
{
    public const int Version = 1;
    public const int MaxMove = 300;
    public const int MaxScroll = 1200;
    public const int MaxText = 100;
    public const int MaxFrameBytes = 1024;
    public const int MinShortcutKeys = 2, MaxShortcutKeys = 4;

    /// <returns>The command, or null with <paramref name="problem"/> saying why the frame was refused.</returns>
    public static ControlCommand? Parse(ReadOnlySpan<byte> frame, out string? problem)
    {
        problem = null;
        if (frame.Length is 0 or > MaxFrameBytes) { problem = "size"; return null; }
        try
        {
            using var doc = JsonDocument.Parse(frame.ToArray());
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("t", out var t) || t.ValueKind != JsonValueKind.String)
            {
                problem = "shape";
                return null;
            }
            switch (t.GetString())
            {
                case "hello":
                    return Int(root, "v") is { } v ? new HelloCommand(v) : Refuse(out problem, "version");
                case "ping":
                    return new PingCommand();
                case "m":
                    return Int(root, "x") is { } mx && Int(root, "y") is { } my
                        ? new MoveCommand(Math.Clamp(mx, -MaxMove, MaxMove), Math.Clamp(my, -MaxMove, MaxMove))
                        : Refuse(out problem, "numbers");
                case "s":
                    return Int(root, "x") is { } sx && Int(root, "y") is { } sy
                        ? new ScrollCommand(Math.Clamp(sx, -MaxScroll, MaxScroll), Math.Clamp(sy, -MaxScroll, MaxScroll))
                        : Refuse(out problem, "numbers");
                case "b":
                    return Str(root, "b") switch { "l" => MouseButton.Left, "r" => MouseButton.Right, "m" => MouseButton.Middle, _ => (MouseButton?)null } is { } button
                           && Bool(root, "d") is { } down
                        ? new ButtonCommand(button, down)
                        : Refuse(out problem, "button");
                case "k":
                    return Str(root, "k") is { } key && ControlKeys.TryGet(key, out _) && Bool(root, "d") is { } keyDown
                        ? new KeyCommand(key, keyDown)
                        : Refuse(out problem, "key");
                case "x":
                    return Str(root, "s") is { Length: > 0 and <= MaxText } text && !HasControlCharacters(text)
                        ? new TextCommand(text)
                        : Refuse(out problem, "text");
                case "c":
                    return Shortcut(root) is { } keys ? new ShortcutCommand(keys) : Refuse(out problem, "shortcut");
                default:
                    return Refuse(out problem, "type");
            }
        }
        catch (JsonException)
        {
            problem = "json";
            return null;
        }
    }

    private static ControlCommand? Refuse(out string? problem, string why)
    {
        problem = why;
        return null;
    }

    private static List<string>? Shortcut(JsonElement root)
    {
        if (!root.TryGetProperty("k", out var array) || array.ValueKind != JsonValueKind.Array) return null;
        var keys = new List<string>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || item.GetString() is not { } name || !ControlKeys.TryGet(name, out _)) return null;
            keys.Add(name);
        }
        return keys.Count is >= MinShortcutKeys and <= MaxShortcutKeys ? keys : null;
    }

    private static int? Int(JsonElement root, string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var value) ? value : null;

    private static string? Str(JsonElement root, string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static bool? Bool(JsonElement root, string name) =>
        root.TryGetProperty(name, out var p) && p.ValueKind is JsonValueKind.True or JsonValueKind.False ? p.GetBoolean() : null;

    // Text is typed as it is; a stray control character (Escape, a bell) is not text.
    private static bool HasControlCharacters(string text) => text.Any(c => char.IsControl(c) && c is not '\n' and not '\t');
}

/// <summary>The keys the phone may press, by name. A name is never a number, so the phone cannot ask for a key that is not listed.</summary>
public static class ControlKeys
{
    /// <summary>Windows virtual-key code, and whether the key needs the extended-key flag.</summary>
    public readonly record struct Key(ushort Code, bool Extended);

    private static readonly Dictionary<string, Key> Table = Build();

    public static bool TryGet(string name, out Key key) => Table.TryGetValue(name, out key);

    /// <summary>Every key name, spelt the way the phone shows it.</summary>
    public static IEnumerable<string> Names => Table.Keys;

    private static Dictionary<string, Key> Build()
    {
        var t = new Dictionary<string, Key>(StringComparer.OrdinalIgnoreCase);
        for (var c = 'A'; c <= 'Z'; c++) t[c.ToString()] = new Key(c, false);
        for (var c = '0'; c <= '9'; c++) t[c.ToString()] = new Key(c, false);
        for (var i = 1; i <= 12; i++) t[$"F{i}"] = new Key((ushort)(0x6F + i), false);
        void Add(string name, ushort code, bool extended = false) => t[name] = new Key(code, extended);
        Add("Esc", 0x1B); Add("Tab", 0x09); Add("Enter", 0x0D); Add("Backspace", 0x08); Add("Space", 0x20);
        Add("Delete", 0x2E, true); Add("Insert", 0x2D, true);
        Add("Left", 0x25, true); Add("Up", 0x26, true); Add("Right", 0x27, true); Add("Down", 0x28, true);
        Add("Home", 0x24, true); Add("End", 0x23, true); Add("PageUp", 0x21, true); Add("PageDown", 0x22, true);
        Add("Ctrl", 0xA2); Add("Alt", 0xA4); Add("Shift", 0xA0); Add("Win", 0x5B, true);
        Add("Print", 0x2C, true); Add("Menu", 0x5D, true);
        return t;
    }
}

/// <summary>What actually moves the mouse and presses keys. Windows' own implementation is in the app; tests use a recording one.</summary>
public interface IInputSink
{
    void Move(int dx, int dy);
    void Button(MouseButton button, bool down);
    void Scroll(int horizontal, int vertical);
    void Key(ControlKeys.Key key, bool down);
    void Text(string text);
}

/// <summary>
/// Applies commands to a sink, remembers what is held down, and lets go of all of it at the end, so a lost connection
/// never leaves a button or key stuck. Also drops commands beyond a rate, so a runaway phone cannot flood the PC.
/// </summary>
public sealed class ControlSession(IInputSink sink, Func<long>? clock = null, int perSecond = 300)
{
    private readonly Func<long> _now = clock ?? (() => Environment.TickCount64);
    private readonly HashSet<MouseButton> _buttons = [];
    private readonly HashSet<string> _keys = new(StringComparer.OrdinalIgnoreCase);
    private long _windowStart;
    private int _count;

    /// <summary>Messages dropped for being over the rate.</summary>
    public int Dropped { get; private set; }

    /// <returns>False if the command was dropped for the rate.</returns>
    public bool Apply(ControlCommand command)
    {
        if (!Allowed()) { Dropped++; return false; }
        switch (command)
        {
            case MoveCommand m: sink.Move(m.X, m.Y); break;
            case ScrollCommand s: sink.Scroll(s.X, s.Y); break;
            case ButtonCommand b:
                if (b.Down ? _buttons.Add(b.Button) : _buttons.Remove(b.Button)) sink.Button(b.Button, b.Down);
                break;
            case KeyCommand k when ControlKeys.TryGet(k.Key, out var key):
                if (k.Down ? _keys.Add(k.Key) : _keys.Remove(k.Key)) sink.Key(key, k.Down);
                break;
            case TextCommand t: sink.Text(t.Text); break;
            case ShortcutCommand c: Shortcut(c.Keys); break;
        }
        return true;
    }

    // Press in order, release in reverse. A key that was already held (a sticky Ctrl) is left held afterwards.
    private void Shortcut(IReadOnlyList<string> names)
    {
        var pressed = new List<(string Name, ControlKeys.Key Key)>();
        foreach (var name in names)
        {
            if (!ControlKeys.TryGet(name, out var key) || _keys.Contains(name)) continue;
            sink.Key(key, true);
            pressed.Add((name, key));
        }
        for (var i = pressed.Count - 1; i >= 0; i--) sink.Key(pressed[i].Key, false);
    }

    /// <summary>Lets go of every button and key still down.</summary>
    public void ReleaseAll()
    {
        foreach (var name in _keys.ToList())
            if (ControlKeys.TryGet(name, out var key)) sink.Key(key, false);
        foreach (var button in _buttons.ToList()) sink.Button(button, false);
        _keys.Clear();
        _buttons.Clear();
    }

    private bool Allowed()
    {
        var now = _now();
        if (now - _windowStart >= 1000) { _windowStart = now; _count = 0; }
        return ++_count <= perSecond;
    }
}
