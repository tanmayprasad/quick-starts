using QuickStarts.App;
using QuickStarts.Core;
using QuickStarts.Core.Plugins;
using Xunit;

namespace QuickStarts.Tests;

public sealed class ShortcutTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("qs-shortcuts").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Every_default_is_valid_and_the_useful_ones_are_there()
    {
        var defaults = ShortcutStore.Defaults();
        foreach (var d in defaults) Assert.Null(ShortcutStore.Problem(d));
        Assert.Contains(defaults, d => d.Label == "Paste" && d.Keys.SequenceEqual(["Ctrl", "V"]));
        Assert.Contains(defaults, d => d.Label == "Task view");
        Assert.Contains(defaults, d => d.Label == "Next desktop" && d.Keys.SequenceEqual(["Ctrl", "Win", "Right"]));
        Assert.Equal(defaults.Count, defaults.Select(d => d.Label).Distinct().Count());
    }

    [Theory]
    [InlineData("", "Ctrl,V", "name")]
    [InlineData("A very long name indeed", "Ctrl,V", "at most")]
    [InlineData("Five", "Ctrl,Alt,Shift,Win,V", "four")]
    [InlineData("Odd", "Ctrl,Fn", "not one this PC can press")]
    [InlineData("Twice", "Ctrl,ctrl,V", "twice")]
    [InlineData("Held", "Ctrl,Shift", "not a modifier")]
    [InlineData("Order", "V,Ctrl", "not a modifier")]
    [InlineData("Letters", "A,B,C", "Only Ctrl")]
    public void What_cannot_be_used_says_why(string label, string keys, string reason)
    {
        var problem = ShortcutStore.Problem(new ShortcutDef(label, [.. keys.Split(',')]));
        Assert.NotNull(problem);
        Assert.Contains(reason, problem);
    }

    [Theory]
    [InlineData("Esc", "Esc")]
    [InlineData("Ctrl", "Ctrl")]
    [InlineData("Ctrl+V", "Ctrl,V")]
    [InlineData("Four", "Ctrl,Alt,Shift,Delete")]
    public void A_key_a_held_modifier_and_a_shortcut_are_all_fine(string label, string keys) =>
        Assert.Null(ShortcutStore.Problem(new ShortcutDef(label, [.. keys.Split(',')])));

    [Fact]
    public void No_keys_is_not_an_item() => Assert.Contains("Choose a key", ShortcutStore.Problem(new ShortcutDef("None", [])));

    [Fact]
    public void The_defaults_show_the_everyday_keys_and_shortcuts_and_keep_the_rest_one_tick_away()
    {
        var all = ShortcutStore.Defaults();
        bool Shown(string label) => all.Single(d => d.Label == label).Show;
        foreach (var label in new[] { "Esc", "Tab", "Enter", "Bksp", "Del", "←", "↑", "↓", "→", "Copy", "Paste", "Cut", "Undo", "Select all", "Save", "Switch window", "Task view", "Show desktop", "Screenshot" })
            Assert.True(Shown(label), label);
        foreach (var label in new[] { "Ctrl", "Alt", "Shift", "Win", "Home", "End", "PgUp", "PgDn", "F1", "F12", "Next desktop", "Previous desktop", "Task Manager" })
            Assert.False(Shown(label), label);
        Assert.Equal(all.Count(d => d.Show), ShortcutStore.Visible(all).Count);
    }

    [Fact]
    public void Hidden_items_are_kept_in_the_file_and_not_sent_to_the_phone()
    {
        var list = ShortcutStore.Defaults();
        ShortcutStore.Save(_dir, list);
        var loaded = ShortcutStore.Load(_dir);
        Assert.Equal(list.Count, loaded.Count);
        Assert.False(loaded.Single(d => d.Label == "F1").Show);
        var shown = ShortcutStore.Visible(loaded);
        Assert.DoesNotContain(shown, d => d.Label == "F1");
        Assert.Contains(shown, d => d.Label == "Paste");
    }

    [Fact]
    public void Everything_unticked_is_an_empty_bar_not_the_defaults()
    {
        ShortcutStore.Save(_dir, [.. ShortcutStore.Defaults().Select(d => d with { Show = false })]);
        Assert.Empty(ShortcutStore.Visible(ShortcutStore.Load(_dir)));
        Assert.NotEmpty(ShortcutStore.Load(_dir));
        var catalogue = new Catalogue(_dir, new PluginHost(new PluginStore(_dir)));
        Assert.Empty(catalogue.Shortcuts());
    }

    [Fact]
    public void A_file_from_before_the_show_choice_means_every_item_is_shown()
    {
        File.WriteAllText(Path.Combine(_dir, ShortcutStore.FileName), """[{"label":"Close tab","keys":["Ctrl","W"]},{"label":"Hidden","keys":["Ctrl","H"],"show":false}]""");
        var loaded = ShortcutStore.Load(_dir);
        Assert.True(loaded[0].Show);
        Assert.False(loaded[1].Show);
    }

    [Fact]
    public void No_file_means_the_defaults_and_a_saved_list_round_trips()
    {
        Assert.Equal(ShortcutStore.Defaults().Count, ShortcutStore.Load(_dir).Count);
        ShortcutStore.Save(_dir, [new("Close tab", ["Ctrl", "W"]), new("Lock", ["Win", "L"])]);
        var loaded = ShortcutStore.Load(_dir);
        Assert.Equal(["Close tab", "Lock"], loaded.Select(s => s.Label));
        Assert.Equal(["Ctrl", "W"], loaded[0].Keys);
    }

    [Fact]
    public void A_list_the_user_emptied_stays_empty()
    {
        ShortcutStore.Save(_dir, []);
        Assert.Empty(ShortcutStore.Load(_dir));
    }

    [Fact]
    public void One_bad_entry_is_dropped_alone_and_keys_use_the_listed_spelling()
    {
        File.WriteAllText(Path.Combine(_dir, ShortcutStore.FileName),
            """[{"label":"Good","keys":["ctrl","v"]},{"label":"","keys":["Ctrl","V"]},{"label":"Bad key","keys":["Ctrl","Fn"]},{"label":"Fine","keys":["Alt","F4"]}]""");
        var loaded = ShortcutStore.Load(_dir);
        Assert.Equal(["Good", "Fine"], loaded.Select(s => s.Label));
        Assert.Equal(["Ctrl", "V"], loaded[0].Keys);
    }

    [Fact]
    public void A_damaged_file_gives_the_defaults()
    {
        File.WriteAllText(Path.Combine(_dir, ShortcutStore.FileName), "not json");
        Assert.Equal(ShortcutStore.Defaults().Count, ShortcutStore.Load(_dir).Count);
    }

    [Fact]
    public void The_list_is_capped()
    {
        ShortcutStore.Save(_dir, [.. Enumerable.Range(0, 130).Select(i => new ShortcutDef($"S{i}", ["Ctrl", "A"]))]);
        Assert.Equal(ShortcutStore.MaxShortcuts, ShortcutStore.Load(_dir).Count);
    }

    [Fact]
    public void Changing_the_list_changes_the_revision_so_the_phone_reloads()
    {
        var catalogue = new Catalogue(_dir, new PluginHost(new PluginStore(_dir)));
        var before = catalogue.Revision();
        Thread.Sleep(30);   // file times have a resolution
        ShortcutStore.Save(_dir, [new("Close tab", ["Ctrl", "W"])]);
        Assert.NotEqual(before, catalogue.Revision());
        Assert.Equal("Close tab", Assert.Single(catalogue.Shortcuts()).Label);
    }

    private static ShortcutDef Run(params ShortcutStep[] steps) => new("Open Notepad", steps[0].Keys ?? [], true, [.. steps]);

    [Fact]
    public void A_shortcut_can_be_several_steps_of_keys_and_text()
    {
        var run = Run(new(["Win", "R"]), new(null, "notepad"), new(["Enter"]));
        Assert.Null(ShortcutStore.Problem(run));
        Assert.Equal("Win+R, then types notepad, then Enter", ShortcutStore.Describe(run));
    }

    [Fact]
    public void An_older_item_is_one_keys_step()
    {
        var step = Assert.Single(ShortcutStore.StepsOf(new ShortcutDef("Paste", ["Ctrl", "V"])));
        Assert.Equal(["Ctrl", "V"], step.Keys);
    }

    [Theory]
    [InlineData("", "Choose a key, or type")]
    [InlineData("both", "not more than one")]
    public void A_step_is_keys_or_text_and_never_empty(string kind, string expected)
    {
        var step = kind == "both" ? new ShortcutStep(["Enter"], "x") : new ShortcutStep(null, "");
        Assert.Contains(expected, ShortcutStore.Problem(Run(new ShortcutStep(["Enter"]), step)));
    }

    [Fact]
    public void Each_step_follows_the_rules_and_the_problem_names_the_step()
    {
        Assert.Contains("Step 2", ShortcutStore.Problem(Run(new(["Enter"]), new(["Ctrl", "Shift"]))));
        Assert.Contains("Step 2", ShortcutStore.Problem(Run(new(["Enter"]), new(null, new string('a', 101)))));
        Assert.Contains("control", ShortcutStore.Problem(Run(new(["Enter"]), new(null, "a\nb")))!);
    }

    [Fact]
    public void A_wait_is_a_step_between_fifty_milliseconds_and_five_seconds()
    {
        var run = Run(new(["Win", "R"]), new(null, null, 300), new(null, "notepad"));
        Assert.Null(ShortcutStore.Problem(run));
        Assert.Equal("Win+R, then waits 0.3 s, then types notepad", ShortcutStore.Describe(run));
        Assert.Contains("between 50 and 5000", ShortcutStore.Problem(Run(new(["Win", "R"]), new(null, null, 10))));
        Assert.Contains("between 50 and 5000", ShortcutStore.Problem(Run(new(["Win", "R"]), new(null, null, 5001))));
        Assert.Contains("not more than one", ShortcutStore.Problem(Run(new(["Tab"]), new(["Enter"], null, 100))));
    }

    [Fact]
    public void A_wait_survives_saving_and_loading()
    {
        ShortcutStore.Save(_dir, [Run(new(["Win", "R"]), new(null, null, 1500))]);
        Assert.Equal(1500, ShortcutStore.Load(_dir)[0].Steps![1].Wait);
    }

    [Fact]
    public void At_most_ten_steps()
    {
        Assert.Null(ShortcutStore.Problem(Run([.. Enumerable.Range(0, 10).Select(_ => new ShortcutStep(["Tab"]))])));
        Assert.Contains("at most 10 steps", ShortcutStore.Problem(Run([.. Enumerable.Range(0, 11).Select(_ => new ShortcutStep(["Tab"]))])));
    }

    [Fact]
    public void Steps_are_saved_and_loaded_and_keys_repeat_the_first_keys_step()
    {
        ShortcutStore.Save(_dir, [Run(new(null, "hi"), new(["win", "r"]))]);
        var loaded = Assert.Single(ShortcutStore.Load(_dir));
        Assert.Equal(["Win", "R"], loaded.Keys);
        Assert.Equal(2, loaded.Steps!.Count);
        Assert.Equal("hi", loaded.Steps[0].Text);
        Assert.Equal(["Win", "R"], loaded.Steps[1].Keys);
    }

    [Fact]
    public void A_file_from_before_steps_still_loads_as_one_step()
    {
        File.WriteAllText(Path.Combine(_dir, ShortcutStore.FileName), "[{\"label\":\"Paste\",\"keys\":[\"Ctrl\",\"V\"],\"show\":true}]");
        var loaded = Assert.Single(ShortcutStore.Load(_dir));
        Assert.Null(loaded.Steps);
        Assert.Equal(["Ctrl", "V"], Assert.Single(ShortcutStore.StepsOf(loaded)).Keys);
    }

    [Fact]
    public void Everything_that_can_be_searched_is_valid_and_has_no_duplicates()
    {
        var all = ShortcutStore.Searchable();
        foreach (var item in all) Assert.Null(ShortcutStore.Problem(item));
        Assert.Equal(all.Count, all.Select(a => a.Label.ToLowerInvariant()).Distinct().Count());
        Assert.Contains(all, a => a.Label == "Reopen tab" && a.Keys.SequenceEqual(["Ctrl", "Shift", "T"]));
        Assert.Contains(all, a => a.Label == "Q");   // every single key is offered
        Assert.Contains(all, a => a.Label == "F12");
        Assert.Single(all, a => a.Keys.SequenceEqual(["Backspace"]));   // Bksp is already there: Backspace is not offered again
    }

    [Theory]
    [InlineData("paste", "Paste")]
    [InlineData("ctrl v", "Paste")]
    [InlineData("CTRL+V", "Paste")]
    [InlineData("f5", "F5")]
    [InlineData("shift t", "Reopen tab")]
    public void Search_finds_by_name_or_by_keys(string query, string expected) =>
        Assert.Contains(ShortcutStore.Search(ShortcutStore.Searchable(), query), a => a.Label == expected);

    [Fact]
    public void An_empty_search_matches_everything_and_nonsense_matches_nothing()
    {
        var all = ShortcutStore.Searchable();
        Assert.Equal(all.Count, ShortcutStore.Search(all, "  ").Count);
        Assert.Empty(ShortcutStore.Search(all, "zzzz qqqq"));
    }
}
