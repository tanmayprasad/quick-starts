using System.Text;
using QuickStarts.Core;
using Xunit;

namespace QuickStarts.Tests;

internal sealed class RecordingSink : IInputSink
{
    public readonly List<string> Log = [];
    public void Move(int dx, int dy) => Log.Add($"move {dx},{dy}");
    public void Button(MouseButton button, bool down) => Log.Add($"button {button} {(down ? "down" : "up")}");
    public void Scroll(int horizontal, int vertical) => Log.Add($"scroll {horizontal},{vertical}");
    public void Key(ControlKeys.Key key, bool down) => Log.Add($"key {key.Code:x2} {(down ? "down" : "up")}");
    public void Text(string text) => Log.Add($"text {text}");
}

public sealed class ControlTests
{
    private static ControlCommand? Parse(string json, out string? problem) => ControlParser.Parse(Encoding.UTF8.GetBytes(json), out problem);

    [Fact]
    public void Good_frames_become_commands()
    {
        Assert.Equal(new HelloCommand(1), Parse("""{"t":"hello","v":1}""", out _));
        Assert.Equal(new MoveCommand(3, -2), Parse("""{"t":"m","x":3,"y":-2}""", out _));
        Assert.Equal(new ButtonCommand(MouseButton.Right, true), Parse("""{"t":"b","b":"r","d":true}""", out _));
        Assert.Equal(new ScrollCommand(0, -120), Parse("""{"t":"s","x":0,"y":-120}""", out _));
        Assert.Equal(new KeyCommand("Enter", true), Parse("""{"t":"k","k":"Enter","d":true}""", out _));
        Assert.Equal(new TextCommand("héllo ✓"), Parse("""{"t":"x","s":"héllo ✓"}""", out _));
        Assert.IsType<PingCommand>(Parse("""{"t":"ping"}""", out _));
        var shortcut = Assert.IsType<ShortcutCommand>(Parse("""{"t":"c","k":["Ctrl","V"]}""", out _));
        Assert.Equal(["Ctrl", "V"], shortcut.Keys);
    }

    [Fact]
    public void Numbers_are_clamped_not_trusted()
    {
        Assert.Equal(new MoveCommand(300, -300), Parse("""{"t":"m","x":99999,"y":-99999}""", out _));
        Assert.Equal(new ScrollCommand(1200, -1200), Parse("""{"t":"s","x":5000,"y":-5000}""", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"x":1}""")]
    [InlineData("""{"t":"nope"}""")]
    [InlineData("""{"t":"m","x":"3","y":1}""")]
    [InlineData("""{"t":"m","x":1.5,"y":1}""")]
    [InlineData("""{"t":"b","b":"x","d":true}""")]
    [InlineData("""{"t":"b","b":"l"}""")]
    [InlineData("""{"t":"k","k":"Fn","d":true}""")]
    [InlineData("""{"t":"k","k":65,"d":true}""")]
    [InlineData("""{"t":"x","s":""}""")]
    [InlineData("""{"t":"x","s":"\u001b[31m"}""")]
    [InlineData("""{"t":"c","k":["Ctrl"]}""")]
    [InlineData("""{"t":"c","k":["Ctrl","Shift","Alt","Win","V"]}""")]
    [InlineData("""{"t":"c","k":["Ctrl","Nope"]}""")]
    [InlineData("""{"t":"c","k":"Ctrl+V"}""")]
    public void Odd_frames_are_refused(string json)
    {
        Assert.Null(Parse(json, out var problem));
        Assert.NotNull(problem);
    }

    [Fact]
    public void Long_text_and_big_frames_are_refused()
    {
        Assert.Null(Parse("{\"t\":\"x\",\"s\":\"" + new string('a', 101) + "\"}", out _));
        Assert.NotNull(Parse("{\"t\":\"x\",\"s\":\"" + new string('a', 100) + "\"}", out _));
        Assert.Null(ControlParser.Parse(new byte[2000], out var problem));
        Assert.Equal("size", problem);
    }

    [Fact]
    public void Keys_are_names_with_the_right_codes()
    {
        Assert.True(ControlKeys.TryGet("v", out var v));
        Assert.Equal(0x56, v.Code);
        Assert.True(ControlKeys.TryGet("F12", out var f12));
        Assert.Equal(0x7B, f12.Code);
        Assert.True(ControlKeys.TryGet("Left", out var left));
        Assert.True(left.Extended);
        Assert.False(ControlKeys.TryGet("0x41", out _));
    }

    [Fact]
    public void Held_buttons_and_keys_are_all_released_at_the_end()
    {
        var sink = new RecordingSink();
        var session = new ControlSession(sink);
        session.Apply(new ButtonCommand(MouseButton.Left, true));
        session.Apply(new ButtonCommand(MouseButton.Left, true));   // a repeat does nothing
        session.Apply(new KeyCommand("Ctrl", true));
        session.Apply(new KeyCommand("A", true));
        session.Apply(new KeyCommand("A", false));
        Assert.Equal(["button Left down", "key a2 down", "key 41 down", "key 41 up"], sink.Log);

        sink.Log.Clear();
        session.ReleaseAll();
        Assert.Equal(["key a2 up", "button Left up"], sink.Log);
        sink.Log.Clear();
        session.ReleaseAll();
        Assert.Empty(sink.Log);
    }

    [Fact]
    public void A_shortcut_presses_in_order_and_releases_in_reverse()
    {
        var sink = new RecordingSink();
        new ControlSession(sink).Apply(new ShortcutCommand(["Ctrl", "Shift", "Esc"]));
        Assert.Equal(["key a2 down", "key a0 down", "key 1b down", "key 1b up", "key a0 up", "key a2 up"], sink.Log);
    }

    [Fact]
    public void A_key_already_held_stays_held_through_a_shortcut()
    {
        var sink = new RecordingSink();
        var session = new ControlSession(sink);
        session.Apply(new KeyCommand("Ctrl", true));
        sink.Log.Clear();
        session.Apply(new ShortcutCommand(["Ctrl", "V"]));
        Assert.Equal(["key 56 down", "key 56 up"], sink.Log);
    }

    [Fact]
    public void Too_many_messages_in_a_second_are_dropped_and_the_count_resets()
    {
        var now = 0L;
        var sink = new RecordingSink();
        var session = new ControlSession(sink, () => now, perSecond: 3);
        for (var i = 0; i < 5; i++) session.Apply(new MoveCommand(1, 1));
        Assert.Equal(3, sink.Log.Count);
        Assert.Equal(2, session.Dropped);
        now = 1000;
        Assert.True(session.Apply(new MoveCommand(1, 1)));
    }
}
