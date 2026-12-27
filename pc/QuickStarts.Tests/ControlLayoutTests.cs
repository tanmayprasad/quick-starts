using QuickStarts.App;
using QuickStarts.Core;
using QuickStarts.Core.Plugins;
using Xunit;

namespace QuickStarts.Tests;

public sealed class ControlLayoutTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("qs-layout").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private static ControlLayout Of(params (string Id, int X, int Y, int W, int H)[] panels) => new(ControlLayoutStore.Columns, [.. panels.Select(p => new LayoutPanel(p.Id, p.X, p.Y, p.W, p.H))], ControlLayoutStore.Rows);

    private static void AssertValid(ControlLayout layout)
    {
        Assert.Contains(layout.Panels, p => p.Id == "pad");
        foreach (var p in layout.Panels)
        {
            Assert.InRange(p.X, 0, ControlLayoutStore.Columns - 1);
            Assert.InRange(p.X + p.W, 1, ControlLayoutStore.Columns);
            Assert.InRange(p.Y + p.H, 1, ControlLayoutStore.Rows);
        }
        for (var i = 0; i < layout.Panels.Count; i++)
            for (var j = i + 1; j < layout.Panels.Count; j++)
                Assert.False(ControlLayoutStore.Overlap(layout.Panels[i], layout.Panels[j]), $"{layout.Panels[i].Id} overlaps {layout.Panels[j].Id}");
    }

    [Fact]
    public void The_default_is_the_original_screen_and_is_valid()
    {
        var layout = ControlLayoutStore.Default();
        AssertValid(layout);
        Assert.Equal(ControlLayoutStore.Normalize(layout), layout, new LayoutComparer());
        Assert.Equal(["pad", "scroll", "windows", "left", "right", "keys", "keyboard"], layout.Panels.Select(p => p.Id));
    }

    [Fact]
    public void No_file_means_the_default_and_a_damaged_file_does_too()
    {
        Assert.Equal(7, ControlLayoutStore.Load(_dir).Panels.Count);
        File.WriteAllText(Path.Combine(_dir, ControlLayoutStore.FileName), "{ not json");
        Assert.Equal(7, ControlLayoutStore.Load(_dir).Panels.Count);
    }

    [Fact]
    public void The_touchpad_can_never_be_missing_or_too_small()
    {
        var layout = ControlLayoutStore.Normalize(Of(("keys", 0, 0, 3, 2)));
        AssertValid(layout);
        var shrunk = ControlLayoutStore.Normalize(Of(("pad", 0, 0, 1, 1)));
        Assert.Equal(3, shrunk.Panels.Single(p => p.Id == "pad").W);
        Assert.Equal(3, shrunk.Panels.Single(p => p.Id == "pad").H);
        Assert.Equal(2, ControlLayoutStore.Normalize(Of(("pad", 0, 0, 5, 8), ("lock", 5, 0, 1, 1))).Panels.Single(p => p.Id == "lock").H);   // other panels are at least 2 tall
    }

    [Fact]
    public void Unknown_and_repeated_panels_are_dropped_and_sizes_are_clamped()
    {
        var layout = ControlLayoutStore.Normalize(Of(("pad", 0, 0, 3, 3), ("evil", 0, 3, 1, 2), ("keys", 3, 3, 9, 40), ("keys", 0, 12, 1, 2)));
        AssertValid(layout);
        Assert.DoesNotContain(layout.Panels, p => p.Id == "evil");
        Assert.Single(layout.Panels, p => p.Id == "keys");
        Assert.True(layout.Panels.Single(p => p.Id == "keys").W <= ControlLayoutStore.Columns);
    }

    [Fact]
    public void Overlaps_are_pushed_down_and_the_touchpad_keeps_its_place()
    {
        var layout = ControlLayoutStore.Normalize(Of(("pad", 0, 0, 6, 4), ("windows", 0, 1, 6, 2), ("keys", 0, 1, 3, 2)));
        AssertValid(layout);
        Assert.Equal(0, layout.Panels.Single(p => p.Id == "pad").Y);
        Assert.True(layout.Panels.Single(p => p.Id == "windows").Y >= 4);
    }

    [Fact]
    public void A_layout_with_no_room_for_everything_falls_back_to_the_default()
    {
        var crowded = Of(("pad", 0, 0, 6, 16), ("windows", 0, 0, 6, 2));
        Assert.Equal(7, ControlLayoutStore.Normalize(crowded).Panels.Count);
    }

    [Fact]
    public void Place_finds_a_free_spot_or_says_there_is_none()
    {
        var layout = ControlLayoutStore.Default();
        var lockPanel = ControlLayoutStore.Place(layout, "lock");
        Assert.NotNull(lockPanel);
        Assert.DoesNotContain(layout.Panels, p => ControlLayoutStore.Overlap(p, lockPanel!));
        Assert.Null(ControlLayoutStore.Place(layout, "pad"));   // already on the grid
        Assert.Null(ControlLayoutStore.Place(layout, "nope"));
        var full = Of(("pad", 0, 0, 6, 16));
        Assert.Null(ControlLayoutStore.Place(full, "keys"));
    }

    [Fact]
    public void A_saved_layout_is_read_back_and_changes_the_revision_so_the_phone_reloads()
    {
        var catalogue = new Catalogue(_dir, new PluginHost(new PluginStore(_dir)));
        var before = catalogue.Revision();
        Thread.Sleep(30);
        ControlLayoutStore.Save(_dir, Of(("pad", 0, 0, 6, 8), ("keyboard", 0, 12, 6, 2)));
        Assert.NotEqual(before, catalogue.Revision());
        var back = catalogue.Layout();
        Assert.Equal(6, back.Panels.Single(p => p.Id == "pad").W);
        Assert.Equal(2, back.Panels.Single(p => p.Id == "keyboard").H);
    }

    private sealed class LayoutComparer : IEqualityComparer<ControlLayout>
    {
        public bool Equals(ControlLayout? a, ControlLayout? b) => a != null && b != null && a.Panels.SequenceEqual(b.Panels);
        public int GetHashCode(ControlLayout l) => l.Panels.Count;
    }
}

public sealed class ControlLayoutEditingTests
{
    private static LayoutPanel P(ControlLayout l, string id) => l.Panels.Single(p => p.Id == id);

    [Fact]
    public void A_panel_dropped_on_another_pushes_it_down()
    {
        var layout = ControlLayoutStore.Default();
        var moved = ControlLayoutStore.Move(layout, "keys", 0, 10);   // where "left" is
        Assert.NotNull(moved);
        Assert.Equal(10, P(moved!, "keys").Y);
        Assert.True(P(moved, "left").Y > 10);
        for (var i = 0; i < moved.Panels.Count; i++)
            for (var j = i + 1; j < moved.Panels.Count; j++)
                Assert.False(ControlLayoutStore.Overlap(moved.Panels[i], moved.Panels[j]));
    }

    [Fact]
    public void A_move_is_kept_on_the_grid_and_refused_when_something_would_fall_off()
    {
        var layout = ControlLayoutStore.Default();
        Assert.Equal(3, P(ControlLayoutStore.Move(layout, "keys", 99, 12)!, "keys").X);   // 3 wide: the last column to start in is 3
        var crowded = new ControlLayout(6, [new("pad", 0, 2, 6, 14), new("keys", 0, 0, 6, 2)], 16);
        Assert.Null(ControlLayoutStore.Move(crowded, "keys", 0, 6));   // the pad would fall off the bottom
        Assert.Null(ControlLayoutStore.Move(layout, "nope", 0, 0));
    }

    [Fact]
    public void Resizing_respects_the_minimum_and_the_grid()
    {
        var layout = ControlLayoutStore.Default();
        Assert.Equal((3, 3), (P(ControlLayoutStore.Resize(layout, "pad", 0, 0)!, "pad").W, P(ControlLayoutStore.Resize(layout, "pad", 0, 0)!, "pad").H));
        Assert.Equal(6, P(ControlLayoutStore.Resize(layout, "windows", 9, 2)!, "windows").W);
        Assert.Equal(2, P(ControlLayoutStore.Resize(layout, "keys", 2, 1)!, "keys").H);   // not below 2 tall
        Assert.Null(ControlLayoutStore.Resize(layout, "keys", 6, 4));   // it would push the keyboard panel off the bottom   // it would push the keyboard panel off the bottom
    }

    [Fact]
    public void A_layout_from_the_first_grid_is_scaled_to_the_finer_one()
    {
        // The first grid's own default becomes the new default.
        var first = new ControlLayout(4,
        [
            new("pad", 0, 0, 3, 5), new("scroll", 3, 0, 1, 5), new("windows", 0, 5, 4, 1),
            new("left", 0, 6, 2, 1), new("right", 2, 6, 2, 1), new("keys", 0, 7, 2, 1), new("keyboard", 2, 7, 2, 1),
        ]);
        Assert.True(ControlLayoutStore.Same(ControlLayoutStore.Default(), ControlLayoutStore.Normalize(first)));

        // A rearranged one keeps its shape: the touchpad full width, a key bar below it.
        var custom = new ControlLayout(4, [new("pad", 0, 0, 4, 6), new("keys", 0, 6, 4, 1)]);
        var scaled = ControlLayoutStore.Normalize(custom);
        Assert.Equal(6, scaled.Panels.Single(p => p.Id == "pad").W);
        Assert.Equal(ControlLayoutStore.Columns, scaled.Columns);
        Assert.Equal(ControlLayoutStore.Rows, scaled.Rows);
        Assert.True(scaled.Panels.Single(p => p.Id == "keys").H >= 2);
    }

    [Fact]
    public void An_old_file_on_disk_without_rows_is_read_as_the_first_grid()
    {
        var dir = Directory.CreateTempSubdirectory("qs-old-layout").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, ControlLayoutStore.FileName),
                "{\"columns\":4,\"panels\":[{\"id\":\"pad\",\"x\":0,\"y\":0,\"w\":4,\"h\":6},{\"id\":\"keys\",\"x\":0,\"y\":6,\"w\":4,\"h\":1}]}");
            var layout = ControlLayoutStore.Load(dir);
            Assert.Equal(6, layout.Panels.Single(p => p.Id == "pad").W);
            Assert.Equal(ControlLayoutStore.Rows, layout.Rows);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void The_touchpad_cannot_be_removed_and_a_removed_panel_can_come_back()
    {
        var layout = ControlLayoutStore.Default();
        Assert.Null(ControlLayoutStore.Remove(layout, "pad"));
        var without = ControlLayoutStore.Remove(layout, "windows")!;
        Assert.DoesNotContain(without.Panels, p => p.Id == "windows");
        var back = ControlLayoutStore.Add(without, "windows")!;
        Assert.Contains(back.Panels, p => p.Id == "windows");
        Assert.Equal(without.Panels.Count + 1, back.Panels.Count);
        Assert.Null(ControlLayoutStore.Add(layout, "pad"));   // already there
    }
}
