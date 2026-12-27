namespace QuickStarts.Core;

/// <summary>One panel on the phone's Control screen: where it sits on the grid and how big it is, in cells.</summary>
public sealed record LayoutPanel(string Id, int X, int Y, int W, int H);

/// <summary>
/// How the phone's Control screen is laid out: a grid of <see cref="ControlLayoutStore.Columns"/> columns and
/// <see cref="ControlLayoutStore.Rows"/> rows, with panels that never overlap. The user arranges it in the manager.
/// </summary>
/// <remarks>
/// <c>Rows</c> was added with the finer grid. A layout without it (an older file, or an older manager) is the first 4 by 9 grid and is
/// scaled up when it is read.
/// </remarks>
public sealed record ControlLayout(int Columns, List<LayoutPanel> Panels, int Rows = 0);

/// <summary>The rules for the layout, and where it is kept. Whatever is read is made valid, so the phone can always draw it.</summary>
public static class ControlLayoutStore
{
    public const string FileName = "control-layout.json";
    public const int Columns = 6, Rows = 16;

    /// <summary>The first grid, 4 columns by 9 rows. Files and phones from before the finer grid use it.</summary>
    public const int LegacyColumns = 4, LegacyRows = 9;

    /// <summary>Every panel the phone knows how to draw, with the size it gets when added.</summary>
    public static readonly IReadOnlyDictionary<string, (string Label, int W, int H)> Panels = new Dictionary<string, (string, int, int)>
    {
        ["pad"] = ("Touchpad", 5, 8),
        ["scroll"] = ("Scroll bar", 1, 8),
        ["windows"] = ("Windows bar", 6, 2),
        ["left"] = ("Left click", 3, 2),
        ["right"] = ("Right click", 3, 2),
        ["keys"] = ("Key bar", 3, 2),
        ["keyboard"] = ("Keyboard", 3, 2),
        ["lock"] = ("Lock", 2, 2),
        ["settings"] = ("Settings", 2, 2),
    };

    /// <summary>The Control screen as it was before the grid: touchpad with its scroll bar, Windows bar, two clicks, key bar and keyboard.</summary>
    public static ControlLayout Default() => new(Columns,
    [
        new("pad", 0, 0, 5, 8), new("scroll", 5, 0, 1, 8), new("windows", 0, 8, 6, 2),
        new("left", 0, 10, 3, 2), new("right", 3, 10, 3, 2), new("keys", 0, 12, 3, 2), new("keyboard", 3, 12, 3, 2),
    ], Rows);

    /// <summary>The same screen on the first, coarser grid.</summary>
    private static ControlLayout LegacyDefault() => new(LegacyColumns,
    [
        new("pad", 0, 0, 3, 5), new("scroll", 3, 0, 1, 5), new("windows", 0, 5, 4, 1),
        new("left", 0, 6, 2, 1), new("right", 2, 6, 2, 1), new("keys", 0, 7, 2, 1), new("keyboard", 2, 7, 2, 1),
    ], LegacyRows);

    /// <summary>The touchpad is at least 3 by 3 squares; any other panel at least a square wide and two tall, so it stays easy to hit.</summary>
    public static (int MinW, int MinH) MinSize(string id) => id == "pad" ? (3, 3) : (1, 2);

    /// <summary>A layout from the first 4 by 9 grid drawn on the current one: each edge moves to the nearest line.</summary>
    public static ControlLayout FromLegacy(ControlLayout old)
    {
        if (Same(old, LegacyDefault())) return Default();
        int Col(int v) => (int)Math.Round(v * (double)Columns / LegacyColumns, MidpointRounding.AwayFromZero);
        int Row(int v) => (int)Math.Round(v * (double)Rows / LegacyRows, MidpointRounding.AwayFromZero);
        var panels = old.Panels.Select(p =>
        {
            var x = Col(p.X); var y = Row(p.Y);
            return new LayoutPanel(p.Id, x, y, Math.Max(1, Col(p.X + p.W) - x), Math.Max(1, Row(p.Y + p.H) - y));
        }).ToList();
        return new ControlLayout(Columns, panels, Rows);
    }

    /// <summary>True when both hold the same panels in the same places (order does not matter).</summary>
    public static bool Same(ControlLayout a, ControlLayout b) =>
        a.Columns == b.Columns && a.Panels.Count == b.Panels.Count
        && a.Panels.OrderBy(p => p.Id, StringComparer.Ordinal).SequenceEqual(b.Panels.OrderBy(p => p.Id, StringComparer.Ordinal));

    /// <summary>A valid layout from anything: unknown and repeated panels dropped, sizes clamped, the touchpad always there, overlaps pushed down.</summary>
    public static ControlLayout Normalize(ControlLayout? layout)
    {
        // A layout drawn on the first grid (no Rows, or 4 columns) is scaled to the current one before anything else.
        if (layout != null && (layout.Rows == 0 || layout.Columns == LegacyColumns)) layout = FromLegacy(layout);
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
        return new ControlLayout(Columns, Rows: Rows, Panels: [.. panels.Select(p => placed.First(q => q.Id == p.Id))]);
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
        id == "pad" || layout.Panels.All(p => p.Id != id) ? null : new ControlLayout(Columns, Rows: Rows, Panels: [.. layout.Panels.Where(p => p.Id != id)]);

    /// <summary>Puts a panel back in the first free spot.</summary>
    public static ControlLayout? Add(ControlLayout layout, string id) =>
        Place(layout, id) is { } placed ? new ControlLayout(Columns, Rows: Rows, Panels: [.. layout.Panels, placed]) : null;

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
        return new ControlLayout(Columns, Rows: Rows, Panels: [.. layout.Panels.Select(p => placed.First(q => q.Id == p.Id))]);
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
