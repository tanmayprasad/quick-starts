namespace QuickStarts.Core;

/// <summary>
/// One item on the phone's key bar. One key (Esc) is a key, one modifier (Ctrl) is a key that stays down for the next one,
/// and two to four keys (Ctrl+V) are pressed together. <paramref name="Show"/> says whether the phone sees it: the PC keeps
/// hidden items too, so a choice can be undone.
/// </summary>
/// <remarks>
/// A button can also run several <paramref name="Steps"/> in a row (Win+R, then type "notepad", then Enter). Without steps,
/// <paramref name="Keys"/> is the one step. With steps, <paramref name="Keys"/> repeats the first keys step, so a phone that
/// only knows the older format still presses something sensible.
/// </remarks>
public sealed record ShortcutDef(string Label, List<string> Keys, bool Show = true, List<ShortcutStep>? Steps = null);

/// <summary>One step of a shortcut: keys pressed together, text typed, or a wait in milliseconds. Exactly one is set.</summary>
public sealed record ShortcutStep(List<string>? Keys = null, string? Text = null, int? Wait = null);

/// <summary>The list of shortcuts the user keeps in <c>shortcuts.json</c>, and the rules every one must meet.</summary>
public static class ShortcutStore
{
    public const string FileName = "shortcuts.json";
    public const int MaxLabel = 20;
    public const int MaxShortcuts = 100;
    public const int MaxSteps = 10;
    public const int MinWait = 50, MaxWait = 5000;

    private static readonly string[] Modifiers = ["Ctrl", "Alt", "Shift", "Win"];

    public static bool IsModifier(string key) => Modifiers.Contains(key, StringComparer.OrdinalIgnoreCase);

    /// <summary>The steps a button runs: its own list, or its keys as the one step.</summary>
    public static List<ShortcutStep> StepsOf(ShortcutDef shortcut) =>
        shortcut.Steps is { Count: > 0 } steps ? steps : [new ShortcutStep(shortcut.Keys ?? [])];

    /// <summary>Why this shortcut cannot be used, in words for the person editing it; null when it is fine.</summary>
    public static string? Problem(ShortcutDef shortcut)
    {
        var label = shortcut.Label?.Trim() ?? "";
        if (label.Length == 0) return "Give it a name.";
        if (label.Length > MaxLabel) return $"The name can have at most {MaxLabel} characters.";
        if (shortcut.Steps is not { Count: > 0 } steps) return KeysProblem(shortcut.Keys ?? [], allowLone: true);
        if (steps.Count > MaxSteps) return $"A shortcut can have at most {MaxSteps} steps.";
        for (var i = 0; i < steps.Count; i++)
        {
            var problem = StepProblem(steps[i], steps.Count == 1);
            if (problem != null) return steps.Count == 1 ? problem : $"Step {i + 1}: {problem}";
        }
        return null;
    }

    /// <summary>Why one step cannot be run; null when it is fine. A step is keys or text, never both and never neither.</summary>
    public static string? StepProblem(ShortcutStep step, bool onlyStep = false)
    {
        var hasKeys = step.Keys is { Count: > 0 };
        var hasText = !string.IsNullOrEmpty(step.Text);
        var hasWait = step.Wait != null;
        if ((hasKeys ? 1 : 0) + (hasText ? 1 : 0) + (hasWait ? 1 : 0) > 1) return "A step is keys, text or a wait, not more than one.";
        if (hasWait) return step.Wait is >= MinWait and <= MaxWait ? null : $"A wait is between {MinWait} and {MaxWait} milliseconds.";
        if (hasKeys) return KeysProblem(step.Keys!, allowLone: true);
        if (!hasText) return "Choose a key, or type some text.";
        if (step.Text!.Length > ControlParser.MaxText) return $"Text can have at most {ControlParser.MaxText} characters.";
        if (step.Text.Any(char.IsControl)) return "Text cannot contain new lines or other control characters. Use an Enter step.";
        return null;
    }

    private static string? KeysProblem(List<string> keys, bool allowLone)
    {
        if (keys.Count < 1) return "Choose a key.";
        if (keys.Count > ControlParser.MaxShortcutKeys) return "A shortcut can have at most four keys.";
        if (keys.Any(k => !ControlKeys.TryGet(k, out _))) return "One of the keys is not one this PC can press.";
        if (keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != keys.Count) return "A key is used twice.";
        if (keys.Count == 1) return allowLone ? null : "Choose a key.";   // a key, or a modifier that stays down for the next key
        if (IsModifier(keys[^1])) return "End the shortcut with a key that is not a modifier.";
        if (keys.Take(keys.Count - 1).Any(k => !IsModifier(k))) return "Only Ctrl, Alt, Shift and Win can be held while the last key is pressed.";
        return null;
    }

    /// <summary>Plain words for a list: "Win+R, then types notepad, then Enter".</summary>
    public static string Describe(ShortcutDef shortcut)
    {
        var steps = StepsOf(shortcut);
        if (steps.Count == 1 && steps[0].Keys is { Count: 1 } one && IsModifier(one[0])) return $"{one[0]}, stays down for the next key";
        return string.Join(", then ", steps.Select(step =>
            step.Wait is { } ms ? $"waits {ms / 1000.0:0.##} s" : step.Keys is { Count: > 0 } keys ? string.Join("+", keys) : $"types {step.Text}"));
    }

    /// <summary>
    /// Everything the bar can offer, in a sensible order. Most-used keys and shortcuts start shown; the rest (function keys,
    /// the held modifiers, page keys) are one tick away in the manager.
    /// </summary>
    public static List<ShortcutDef> Defaults()
    {
        ShortcutDef Key(string label, string key, bool show) => new(label, [key], show);
        ShortcutDef Combo(string label, bool show, params string[] keys) => new(label, [.. keys], show);
        var list = new List<ShortcutDef>
        {
            Key("Ctrl", "Ctrl", false), Key("Alt", "Alt", false), Key("Shift", "Shift", false), Key("Win", "Win", false),
            Key("Esc", "Esc", true), Key("Tab", "Tab", true), Key("Enter", "Enter", true), Key("Bksp", "Backspace", true), Key("Del", "Delete", true),
            Key("←", "Left", true), Key("↑", "Up", true), Key("↓", "Down", true), Key("→", "Right", true),
            Key("Home", "Home", false), Key("End", "End", false), Key("PgUp", "PageUp", false), Key("PgDn", "PageDown", false),
        };
        for (var i = 1; i <= 12; i++) list.Add(Key($"F{i}", $"F{i}", false));
        list.AddRange(
        [
            Combo("Copy", true, "Ctrl", "C"), Combo("Paste", true, "Ctrl", "V"), Combo("Cut", true, "Ctrl", "X"),
            Combo("Undo", true, "Ctrl", "Z"), Combo("Select all", true, "Ctrl", "A"), Combo("Save", true, "Ctrl", "S"),
            Combo("Switch window", true, "Alt", "Tab"), Combo("Task view", true, "Win", "Tab"), Combo("Show desktop", true, "Win", "D"),
            Combo("Next desktop", false, "Ctrl", "Win", "Right"), Combo("Previous desktop", false, "Ctrl", "Win", "Left"),
            Combo("Task Manager", false, "Ctrl", "Shift", "Esc"), Combo("Screenshot", true, "Win", "Shift", "S"),
        ]);
        return list;
    }

    /// <summary>Ready-made shortcuts to offer beyond the original bar.</summary>
    public static readonly (string Label, string[] Keys)[] Common =
    [
        ("Copy", ["Ctrl", "C"]), ("Paste", ["Ctrl", "V"]), ("Cut", ["Ctrl", "X"]), ("Undo", ["Ctrl", "Z"]), ("Redo", ["Ctrl", "Y"]),
        ("Select all", ["Ctrl", "A"]), ("Save", ["Ctrl", "S"]), ("Find", ["Ctrl", "F"]), ("Screenshot", ["Win", "Shift", "S"]),
        ("Task view", ["Win", "Tab"]), ("Show desktop", ["Win", "D"]), ("Lock screen", ["Win", "L"]), ("Close window", ["Alt", "F4"]),
        ("New tab", ["Ctrl", "T"]), ("Close tab", ["Ctrl", "W"]), ("Reopen tab", ["Ctrl", "Shift", "T"]), ("Refresh", ["F5"]),
        ("Address bar", ["Ctrl", "L"]), ("Emoji", ["Win", "Period"]),
    ];

    /// <summary>
    /// Everything that can be put on the bar, for searching: the original items, the ready-made shortcuts, and every single key the
    /// PC can press. A key already offered under another name (Bksp for Backspace) is not offered twice.
    /// </summary>
    public static List<ShortcutDef> Searchable()
    {
        var all = Defaults();
        foreach (var (label, keys) in Common)
            if (!all.Any(a => a.Label.Equals(label, StringComparison.OrdinalIgnoreCase)) && Problem(new ShortcutDef(label, [.. keys])) == null)
                all.Add(new ShortcutDef(label, [.. keys]));
        foreach (var key in ControlKeys.Names.Where(k => !IsModifier(k)))
            if (!all.Any(a => a.Keys.Count == 1 && a.Keys[0].Equals(key, StringComparison.OrdinalIgnoreCase)))
                all.Add(new ShortcutDef(key, [key]));
        return all;
    }

    /// <summary>The items that match every word typed, in the label or the keys ("ctrl v", "copy", "f5"). An empty query matches all.</summary>
    public static List<ShortcutDef> Search(IEnumerable<ShortcutDef> items, string query)
    {
        var words = (query ?? "").Split([' ', '+', ','], StringSplitOptions.RemoveEmptyEntries);
        return items.Where(i =>
        {
            var hay = i.Label + " " + string.Join(' ', i.Keys);
            return words.All(w => hay.Contains(w, StringComparison.OrdinalIgnoreCase));
        }).ToList();
    }

    /// <summary>What the phone is shown: only the items marked to show, in the user's order. Can be none.</summary>
    public static List<ShortcutDef> Visible(IEnumerable<ShortcutDef> all) => all.Where(s => s.Show).ToList();

    /// <summary>
    /// The user's list. No file means the defaults; a file that cannot be read does too. A list the user emptied stays empty,
    /// and one bad entry is dropped on its own, so a typo never takes the whole list with it.
    /// </summary>
    public static List<ShortcutDef> Load(string dir)
    {
        List<ShortcutDef>? saved;
        try { saved = DataDir.Load(Path.Combine(dir, FileName), Json.Default.ListShortcutDef); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException) { return Defaults(); }
        if (saved == null) return Defaults();
        return saved
            .Where(s => s != null && Problem(s) == null)
            .Select(Normalize)
            .Take(MaxShortcuts)
            .ToList();
    }

    public static void Save(string dir, List<ShortcutDef> shortcuts)
    {
        Directory.CreateDirectory(dir);
        DataDir.Save(Path.Combine(dir, FileName), shortcuts, Json.Default.ListShortcutDef);
    }

    /// <summary>The list's own spelling of every key, and Keys kept in step with the first keys step.</summary>
    private static ShortcutDef Normalize(ShortcutDef s)
    {
        var keys = s.Keys is { Count: > 0 } k ? k.Select(Canonical).ToList() : [];
        if (s.Steps is not { Count: > 0 } steps) return new ShortcutDef(s.Label.Trim(), keys, s.Show);
        var canon = steps.Select(step => step.Keys is { Count: > 0 } sk ? new ShortcutStep([.. sk.Select(Canonical)]) : new ShortcutStep(null, step.Text, step.Wait)).ToList();
        return new ShortcutDef(s.Label.Trim(), canon.FirstOrDefault(x => x.Keys != null)?.Keys ?? [], s.Show, canon);
    }

    // The names the phone shows are the list's own spelling, whatever case was saved.
    private static string Canonical(string key) =>
        ControlKeys.Names.FirstOrDefault(n => n.Equals(key, StringComparison.OrdinalIgnoreCase)) ?? key;
}
