using QuickStarts.Core;
using QuickStarts.Core.Plugins;

namespace QuickStarts.Tests;

internal sealed class FakeGroupActions : IGroupActions
{
    public HashSet<string> Open { get; } = [];
    public List<string> Calls { get; } = [];
    public HashSet<string> Slow { get; } = [];
    public HashSet<string> Stubborn { get; } = [];
    public ActionOutcome? Outcome { get; set; } = new(true);
    public TaskCompletionSource? Hold { get; set; }

    public string? Name(string appId) => appId == "gone" ? null : appId.ToUpperInvariant();
    public bool IsOpen(string appId) => Open.Contains(appId);
    public string? Start(string appId)
    {
        Calls.Add("start " + appId);
        return appId == "broken" ? null : Open.Add(appId) ? "started" : "focused";
    }
    public string? Close(string appId)
    {
        Calls.Add("close " + appId);
        if (Slow.Contains(appId) || Stubborn.Contains(appId)) return "stillOpen";
        return Open.Remove(appId) ? "closed" : "notRunning";
    }
    public async Task<ActionOutcome?> ChooseAsync(string appId, string actionId)
    {
        Calls.Add($"choose {appId} {actionId}");
        if (Hold != null) await Hold.Task;
        return Outcome;
    }
}

public sealed class GroupTests
{
    private readonly FakeGroupActions _pc = new();
    private readonly List<TimeSpan> _waits = [];
    private GroupRunner Runner => new(_pc, t => { _waits.Add(t); return Task.CompletedTask; });

    private static AppGroup Group(params GroupItem[] items) => new("g1", "Work", [.. items]);

    private async Task<List<string>> Results(AppGroup group, bool close = false) =>
        (await Runner.RunAsync(group, close))!.Select(r => r.Result).ToList();

    [Fact]
    public async Task Starts_in_order_and_one_failure_does_not_stop_the_rest()
    {
        _pc.Open.Add("b");
        var results = await Results(Group(new("a"), new("b"), new("gone"), new("broken"), new("c", DelaySeconds: 500)));
        Assert.Equal(["started", "alreadyOpen", "missing", "failed", "started"], results);
        Assert.Equal(["start a", "start broken", "start c"], _pc.Calls);   // an open app is left alone
        Assert.Equal([TimeSpan.FromSeconds(AppGroup.MaxDelaySeconds)], _waits);
    }

    [Fact]
    public async Task A_saved_choice_is_made_before_starting_even_when_open()
    {
        _pc.Open.Add("steam");
        Assert.Equal(["alreadyOpen"], await Results(Group(new GroupItem("steam", ActionId: "42", ActionLabel: "Second"))));
        Assert.Equal(["choose steam 42", "start steam"], _pc.Calls);
    }

    [Fact]
    public async Task A_refused_or_vanished_choice_starts_nothing()
    {
        var group = Group(new GroupItem("steam", ActionId: "42", ActionLabel: "Second"));
        _pc.Outcome = new ActionOutcome(false, "A game is running.");
        var refused = Assert.Single((await Runner.RunAsync(group, close: false))!);
        Assert.Equal(("done", "A game is running."), (refused.Result, refused.Message));

        _pc.Outcome = null;
        var gone = Assert.Single((await Runner.RunAsync(group, close: false))!);
        Assert.Equal("failed", gone.Result);
        Assert.Contains("Second", gone.Message);
        Assert.DoesNotContain("start steam", _pc.Calls);
    }

    [Fact]
    public async Task Closes_in_reverse_order()
    {
        _pc.Open.Add("a");
        Assert.Equal(["notRunning", "closed"], await Results(Group(new("a"), new("b")), close: true));
        Assert.Equal(["close b", "close a"], _pc.Calls);
    }

    [Fact]
    public async Task An_app_that_is_only_slow_to_close_is_reported_closed()
    {
        _pc.Open.UnionWith(["editor", "slow"]);
        _pc.Stubborn.Add("editor");
        _pc.Slow.Add("slow");   // says still open, and is gone by the second look
        var runner = new GroupRunner(_pc, _ => { _pc.Open.Remove("slow"); return Task.CompletedTask; });
        var results = await runner.RunAsync(Group(new("editor"), new("slow")), close: true);
        Assert.Equal(["closed", "stillOpen"], results!.Select(r => r.Result));
    }

    [Theory]
    [InlineData(@"C:\d\Discord\app-1.0.9273\Discord.exe", @"C:\d\Discord\Discord.exe", "com.squirrel.Discord.Discord", true)]
    [InlineData(@"C:\d\Discord\app-1.0.9273\Discord.exe", @"C:\d\Discord\Update.exe", "com.squirrel.Discord.Discord", true)]
    [InlineData(@"C:\d\Discord\app-1.0.9273\Other.exe", @"C:\d\Discord\Discord.exe", "com.squirrel.Discord.Discord", false)]
    [InlineData(@"C:\d\Elsewhere\app-1.0.0\Discord.exe", @"C:\d\Discord\Discord.exe", "x", false)]
    [InlineData(@"C:\d\Discord\app-data\Discord.exe", @"C:\d\Discord\Discord.exe", "x", false)]
    public void A_versioned_install_counts_as_the_app(string exe, string target, string name, bool expected) =>
        Assert.Equal(expected, AppMatcher.Matches(name, target, "", "", exe));

    [Fact]
    public void Every_program_quits_completely_unless_the_user_says_otherwise()
    {
        const string discord = @"C:\d\Discord\Discord.exe", editor = @"C:\e\editor.exe";
        var user = Customizations.Empty;
        Assert.True(QuitRules.Applies(user, "d", "com.squirrel.Discord.Discord", discord));
        Assert.True(QuitRules.Applies(user, "e", "Editor", editor), "an ordinary program quits by default now");
        Assert.False(QuitRules.Applies(user, "s", "Store.App!x", ""), "a Store app has no program to quit");
        user = user with { Quit = new() { ["d"] = false, ["e"] = false, ["s"] = true } };
        Assert.False(QuitRules.Applies(user, "d", "com.squirrel.Discord.Discord", discord), "the user's choice wins");
        Assert.False(QuitRules.Applies(user, "e", "Editor", editor));
        Assert.False(QuitRules.Applies(user, "s", "Store.App!x", ""));
        Assert.False(QuitRules.CanQuit(@"C:\Windows\explorer.exe"));
    }

    [Fact]
    public void Choices_from_before_the_quit_setting_still_load()
    {
        var dir = Directory.CreateTempSubdirectory("qs-old").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, Customizations.FileName), """{"hidden":["h"],"custom":[],"processNames":{}}""");
            var old = Customizations.Load(dir);
            Assert.Equal("h", Assert.Single(old.Hidden));
            Assert.Null(old.Quit);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task A_group_cannot_run_twice_at_once()
    {
        _pc.Hold = new TaskCompletionSource();
        var runner = Runner;
        var group = Group(new GroupItem("steam", ActionId: "42"));
        var first = runner.RunAsync(group, close: false);
        Assert.Null(await runner.RunAsync(group, close: false));
        _pc.Hold.SetResult();
        Assert.NotNull(await first);
        Assert.NotNull(await runner.RunAsync(group, close: false));
    }

    [Fact]
    public void Groups_are_saved_and_a_broken_file_is_ignored()
    {
        var dir = Directory.CreateTempSubdirectory("qs-groups").FullName;
        try
        {
            Assert.Empty(AppGroup.Load(dir));
            AppGroup.Save(dir, [Group(new GroupItem("a", 5, "42", "Second"))]);
            var item = Assert.Single(Assert.Single(AppGroup.Load(dir)).Items);
            Assert.Equal(new GroupItem("a", 5, "42", "Second"), item);
            File.WriteAllText(Path.Combine(dir, AppGroup.FileName), "not json");
            Assert.Empty(AppGroup.Load(dir));
        }
        finally { Directory.Delete(dir, true); }
    }
}
