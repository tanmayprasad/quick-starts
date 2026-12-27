using System.Runtime.InteropServices;
using QuickStarts.Core;

namespace QuickStarts.App;

/// <summary>
/// Moves the mouse and presses keys with SendInput, as the signed-in user. Windows does not deliver this input to windows
/// running as administrator, to the lock screen, or to the UAC prompt: those cannot be reached from here.
/// </summary>
public sealed unsafe partial class WinInput : IInputSink
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y;
        public uint Data, Flags, Time;
        public nint Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyInput
    {
        public ushort Code, Scan;
        public uint Flags, Time;
        public nint Extra;
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public MouseInput Mouse;
        [FieldOffset(8)] public KeyInput Key;
    }

    [LibraryImport("user32.dll")]
    private static partial uint SendInput(uint count, Input* inputs, int size);

    private const uint Move_ = 0x0001, LeftDown = 0x0002, LeftUp = 0x0004, RightDown = 0x0008, RightUp = 0x0010,
        MiddleDown = 0x0020, MiddleUp = 0x0040, Wheel = 0x0800, HWheel = 0x1000;
    private const uint Extended = 0x0001, KeyUp = 0x0002, Unicode = 0x0004;

    private static void Send(Input input) => SendInput(1, &input, sizeof(Input));

    private static void SendMouse(uint flags, int x = 0, int y = 0, int data = 0) =>
        Send(new Input { Type = 0, Mouse = new MouseInput { X = x, Y = y, Flags = flags, Data = (uint)data } });

    public void Move(int dx, int dy)
    {
        if (dx != 0 || dy != 0) SendMouse(Move_, dx, dy);
    }

    public void Button(MouseButton button, bool down) => SendMouse(button switch
    {
        MouseButton.Left => down ? LeftDown : LeftUp,
        MouseButton.Right => down ? RightDown : RightUp,
        _ => down ? MiddleDown : MiddleUp,
    });

    public void Scroll(int horizontal, int vertical)
    {
        // The phone's "up" is negative; the wheel's "up" is positive.
        if (vertical != 0) SendMouse(Wheel, data: -vertical);
        if (horizontal != 0) SendMouse(HWheel, data: horizontal);
    }

    public void Key(ControlKeys.Key key, bool down) =>
        Send(new Input { Type = 1, Key = new KeyInput { Code = key.Code, Flags = (key.Extended ? Extended : 0) | (down ? 0 : KeyUp) } });

    public void Text(string text)
    {
        foreach (var c in text)
        {
            // Line ends and tabs are keys; everything else is typed as the character itself, so any language works.
            if (c == '\n') { Press("Enter"); continue; }
            if (c == '\t') { Press("Tab"); continue; }
            if (char.IsControl(c)) continue;
            Send(new Input { Type = 1, Key = new KeyInput { Scan = c, Flags = Unicode } });
            Send(new Input { Type = 1, Key = new KeyInput { Scan = c, Flags = Unicode | KeyUp } });
        }
    }

    private void Press(string name)
    {
        if (!ControlKeys.TryGet(name, out var key)) return;
        Key(key, true);
        Key(key, false);
    }
}
