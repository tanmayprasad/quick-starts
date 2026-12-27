using QuickStarts.Core;
using Xunit;

namespace QuickStarts.Tests;

public sealed class KeyRecorderTests
{
    private static List<string>? Record(params (string Key, bool Down)[] events)
    {
        var recorder = new KeyRecorder();
        foreach (var (key, down) in events) recorder.Feed(key, down);
        return recorder.Result;
    }

    [Fact]
    public void A_held_combination_is_recorded_when_everything_is_let_go()
    {
        Assert.Equal(["Ctrl", "Shift", "Esc"], Record(("Shift", true), ("Ctrl", true), ("Esc", true), ("Esc", false), ("Ctrl", false), ("Shift", false)));
    }

    [Fact]
    public void Nothing_is_recorded_while_a_key_is_still_down()
    {
        var recorder = new KeyRecorder();
        recorder.Feed("Ctrl", true);
        recorder.Feed("V", true);
        recorder.Feed("V", false);
        Assert.False(recorder.Finished);
        Assert.True(recorder.Feed("Ctrl", false));
        Assert.Equal(["Ctrl", "V"], recorder.Result);
    }

    [Fact]
    public void A_single_key_and_a_lone_modifier_are_recorded()
    {
        Assert.Equal(["Esc"], Record(("Esc", true), ("Esc", false)));
        Assert.Equal(["Ctrl"], Record(("Ctrl", true), ("Ctrl", false)));
    }

    [Fact]
    public void Two_ordinary_keys_keep_the_last_one_and_keys_the_pc_cannot_press_are_ignored()
    {
        Assert.Equal(["Ctrl", "B"], Record(("Ctrl", true), ("A", true), ("B", true), ("B", false), ("A", false), ("Ctrl", false)));
        Assert.Equal(["A"], Record(("CapsLock", true), ("A", true), ("A", false), ("CapsLock", false)));
    }

    [Fact]
    public void Four_modifiers_and_a_key_are_cut_to_the_four_the_phone_can_send()
    {
        var keys = Record(("Ctrl", true), ("Alt", true), ("Shift", true), ("Win", true), ("K", true), ("K", false), ("Win", false), ("Shift", false), ("Alt", false), ("Ctrl", false));
        Assert.Equal(4, keys!.Count);
        Assert.Equal("K", keys[^1]);
        Assert.Null(ShortcutStore.StepProblem(new ShortcutStep(keys)));
    }

    [Fact]
    public void Reset_starts_again()
    {
        var recorder = new KeyRecorder();
        recorder.Feed("A", true);
        recorder.Feed("A", false);
        recorder.Reset();
        Assert.Null(recorder.Result);
        recorder.Feed("B", true);
        recorder.Feed("B", false);
        Assert.Equal(["B"], recorder.Result);
    }
}
