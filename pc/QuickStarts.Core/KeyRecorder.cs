namespace QuickStarts.Core;

/// <summary>
/// Turns the keys a person presses into one shortcut, the way Stream Deck and PowerToys do: hold a combination, let go, and it
/// is recorded. Plain logic, so it is tested without a window; the manager feeds it key events.
/// </summary>
public sealed class KeyRecorder
{
    private static readonly string[] ModifierOrder = ["Ctrl", "Alt", "Shift", "Win"];
    private readonly HashSet<string> _down = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _seen = [];

    /// <summary>The recorded keys once everything has been let go, else null.</summary>
    public List<string>? Result { get; private set; }

    public bool Finished => Result != null;

    public bool IsHolding => _down.Count > 0;

    public void Reset()
    {
        _down.Clear();
        _seen.Clear();
        Result = null;
    }

    /// <summary>A key went down or up. Keys the PC cannot press are ignored. Returns true when the recording just finished.</summary>
    public bool Feed(string key, bool down)
    {
        if (Finished || !ControlKeys.TryGet(key, out _)) return false;
        var name = ControlKeys.Names.First(n => n.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (down)
        {
            _down.Add(name);
            if (!_seen.Contains(name)) _seen.Add(name);
            return false;
        }
        _down.Remove(name);
        if (_down.Count > 0 || _seen.Count == 0) return false;
        Result = Build(_seen);
        return true;
    }

    /// <summary>Modifiers first, in the usual order, then the last other key that was pressed; a lone modifier stays alone.</summary>
    public static List<string> Build(IReadOnlyList<string> pressed)
    {
        var mods = ModifierOrder.Where(m => pressed.Contains(m)).ToList();
        var last = pressed.LastOrDefault(k => !ShortcutStore.IsModifier(k));
        if (last == null) return mods.Take(1).ToList();
        return [.. mods.Take(ControlParser.MaxShortcutKeys - 1), last];
    }
}
