namespace QuickStarts.Core;

/// <summary>One panel on the phone's Control screen: where it sits on the grid and how big it is, in cells.</summary>
public sealed record LayoutPanel(string Id, int X, int Y, int W, int H);

/// <summary>
/// How the phone's Control screen is laid out: a grid of <see cref="ControlLayoutStore.Columns"/> columns and
/// <see cref="ControlLayoutStore.Rows"/> rows, with panels that never overlap. The user arranges it in the manager.
/// </summary>
public sealed record ControlLayout(int Columns, List<LayoutPanel> Panels);

/// <summary>The rules for the layout, and where it is kept. Whatever is read is made valid, so the phone can always draw it.</summary>
public static class ControlLayoutStore
{
    public const string FileName = "control-layout.json";
    public const int Columns = 4, Rows = 9;

    /// <summary>Every panel the phone knows how to draw, with the size it gets when added.</summary>
    public static readonly IReadOnlyDictionary<string, (string Label, int W, int H)> Panels = new Dictionary<string, (string, int, int)>
    {
        ["pad"] = ("Touchpad", 3, 5),
        ["scroll"] = ("Scroll bar", 1, 5),
        ["windows"] = ("Windows bar", 4, 1),
        ["left"] = ("Left click", 2, 1),
        ["right"] = ("Right click", 2, 1),
        ["keys"] = ("Key bar", 2, 1),
        ["keyboard"] = ("Keyboard", 2, 1),
        ["lock"] = ("Lock", 1, 1),
        ["settings"] = ("Settings", 1, 1),
    };

    /// <summary>The Control screen as it was before the grid: touchpad with its scroll bar, Windows bar, two clicks, key bar and keyboard.</summary>
    public static ControlLayout Default() => new(Columns,
    [
        new("pad", 0, 0, 3, 5), new("scroll", 3, 0, 1, 5), new("windows", 0, 5, 4, 1),
        new("left", 0, 6, 2, 1), new("right", 2, 6, 2, 1), new("keys", 0, 7, 2, 1), new("keyboard", 2, 7, 2, 1),
    ]);

    public static (int MinW, int MinH) MinSize(string id) => id == "pad" ? (2, 2) : (1, 1);

    /// <summary>A valid layout from anything: unknown and repeated panels dropped, sizes clamped, the touchpad always there, overlaps pushed down.</summary>
    public static ControlLayout Normalize(ControlLayout? layout)
    {
        var panels = new List<LayoutPanel>();
        foreach (var p in layout?.Panels ?? [])
        {
            if (p == null || !Panels.ContainsKey(p.Id) || panels.Any(q => q.Id == p.Id)) continue;
            var (minW, minH) = MinSize(p.Id);
            var w = Math.Clamp(p.W, minW, Columns);
            var h = Math.Clamp(p.H, minH, Rows);
            panels.Add(new LayoutPanel(p.Id, Math.Clamp(p.X, 0, Columns - w), Math.Clamp(p.Y, 0, Rows - h), w, h));
        }
        if (!panels.Any(p => p.Id == "pad")) panels.Insert(0, Default().Panels[0]);

        // Overlaps are pushed down; the touchpad keeps its place and the rest give way in reading order.
        var placed = new List<LayoutPanel>();
        foreach (var p in panels.OrderBy(p => p.Id == "pad" ? 0 : 1).ThenBy(p => p.Y).ThenBy(p => p.X))
        {
            var q = p;
            while (placed.Any(o => Overlap(o, q))) q = q with { Y = q.Y + 1 };
            if (q.Y + q.H > Rows) return Default();   // no room: start again rather than lose a panel
            placed.Add(q);
        }
        return new ControlLayout(Columns, [.. panels.Select(p => placed.First(q => q.Id == p.Id))]);
    }

    // ---- editing: each returns the new layout, or null when the change cannot be made ----

    /// <summary>Moves a panel to a cell (kept on the grid). Whatever it lands on is pushed down; null when something would fall off.</summary>
    public static ControlLayout? Move(ControlLayout layout, string id, int x, int y)
    {
        var p = layout.Panels.FirstOrDefault(q => q.Id == id);
        if (p == null) return null;
        return Arrange(layout, p with { X = Math.Clamp(x, 0, Columns - p.W), Y = Math.Clamp(y, 0, Rows - p.H) });
    }

    /// <summary>Resizes a panel (not below its minimum, not off the grid). Neighbours are pushed down; null when something would fall off.</summary>
    public static ControlLayout? Resize(ControlLayout layout, string id, int w, int h)
    {
        var p = layout.Panels.FirstOrDefault(q => q.Id == id);
        if (p == null) return null;
        var (minW, minH) = MinSize(id);
        return Arrange(layout, p with { W = Math.Clamp(w, minW, Columns - p.X), H = Math.Clamp(h, minH, Rows - p.Y) });
    }

    /// <summary>Takes a panel off the grid. The touchpad cannot be removed.</summary>
    public static ControlLayout? Remove(ControlLayout layout, string id) =>
        id == "pad" || layout.Panels.All(p => p.Id != id) ? null : new ControlLayout(Columns, [.. layout.Panels.Where(p => p.Id != id)]);

    /// <summary>Puts a panel back in the first free spot.</summary>
    public static ControlLayout? Add(ControlLayout layout, string id) =>
        Place(layout, id) is { } placed ? new ControlLayout(Columns, [.. layout.Panels, placed]) : null;

    private static ControlLayout? Arrange(ControlLayout layout, LayoutPanel changed)
    {
        var placed = new List<LayoutPanel> { changed };
        foreach (var o in layout.Panels.Where(p => p.Id != changed.Id).OrderBy(p => p.Y).ThenBy(p => p.X))
        {
            var q = o;
            while (placed.Any(r => Overlap(r, q))) q = q with { Y = q.Y + 1 };
            if (q.Y + q.H > Rows) return null;
            placed.Add(q);
        }
        return new ControlLayout(Columns, [.. layout.Panels.Select(p => placed.First(q => q.Id == p.Id))]);
    }

    public static bool Overlap(LayoutPanel a, LayoutPanel b) =>
        a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;

    /// <summary>The first free spot of the panel's usual size, or null when the grid has no room for it.</summary>
    public static LayoutPanel? Place(ControlLayout layout, string id)
    {
        if (!Panels.TryGetValue(id, out var info) || layout.Panels.Any(p => p.Id == id)) return null;
        for (var y = 0; y + info.H <= Rows; y++)
            for (var x = 0; x + info.W <= Columns; x++)
            {
                var candidate = new LayoutPanel(id, x, y, info.W, info.H);
                if (!layout.Panels.Any(p => Overlap(p, candidate))) return candidate;
            }
        return null;
    }

    public static ControlLayout Load(string dir)
    {
        try { return Normalize(DataDir.Load(Path.Combine(dir, FileName), Json.Default.ControlLayout) ?? Default()); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException) { return Default(); }
    }

    public static void Save(string dir, ControlLayout layout)
    {
        Directory.CreateDirectory(dir);
        DataDir.Save(Path.Combine(dir, FileName), Normalize(layout), Json.Default.ControlLayout);
    }
}
