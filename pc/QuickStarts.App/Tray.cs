using System.Runtime.InteropServices;
using QuickStarts.Core;

namespace QuickStarts.App;

/// <summary>
/// The notification area icon, in plain Win32 so the agent stays small and can be compiled natively.
/// <see cref="Run"/> blocks its thread until Exit is chosen.
/// </summary>
public static unsafe partial class Tray
{
    private const uint Callback = 0x8000 + 1;   // WM_APP + 1
    private const int Open = 1, Pause = 2, Exit = 3, AllowControl = 4;

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public uint Size, Style;
        public delegate* unmanaged<nint, uint, nint, nint, nint> Procedure;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background;
        public char* MenuName, ClassName;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, CallbackMessage;
        public nint Icon;
        public fixed char Tip[128];
        public uint State, StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char InfoTitle[64];
        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nint W, L;
        public uint Time;
        public int X, Y;
    }

    [LibraryImport("user32.dll")] private static partial ushort RegisterClassExW(in WindowClass info);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial nint CreateWindowExW(uint exStyle, string className, string title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [LibraryImport("user32.dll")] private static partial nint DefWindowProcW(nint window, uint message, nint w, nint l);
    [LibraryImport("user32.dll")] private static partial int GetMessageW(out Message message, nint window, uint min, uint max);
    [LibraryImport("user32.dll")] private static partial nint DispatchMessageW(in Message message);
    [LibraryImport("user32.dll")] private static partial void PostQuitMessage(int code);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial uint RegisterWindowMessageW(string name);
    [LibraryImport("user32.dll")] private static partial nint CreatePopupMenu();
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int AppendMenuW(nint menu, uint flags, nint id, string? text);
    [LibraryImport("user32.dll")] private static partial int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint rect);
    [LibraryImport("user32.dll")] private static partial int DestroyMenu(nint menu);
    [LibraryImport("user32.dll")] private static partial int GetCursorPos(out Point point);
    [LibraryImport("user32.dll")] private static partial int SetForegroundWindow(nint window);
    [LibraryImport("shell32.dll")] private static partial int Shell_NotifyIconW(uint action, IconData* data);
    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial uint ExtractIconExW(string file, int index, out nint large, out nint small, uint count);

    private static nint _window, _icon;
    private static uint _taskbarCreated;
    private static Func<bool> _isPaused = () => false;
    private static Func<bool> _isControlAllowed = () => false;
    private static Func<bool> _isControlling = () => false;
    private static Action<int> _choose = _ => { };

    public static void Run(Action openManager, Func<bool> isPaused, Action<bool> setPaused, Func<bool> isControlAllowed,
        Action<bool> setControlAllowed, Func<bool> isControlling, Action exit)
    {
        _isPaused = isPaused;
        _isControlAllowed = isControlAllowed;
        _isControlling = isControlling;
        _choose = choice =>
        {
            if (choice == Open) openManager();
            else if (choice == Pause) setPaused(!isPaused());
            else if (choice == AllowControl) setControlAllowed(!isControlAllowed());
            else if (choice == Exit) { exit(); PostQuitMessage(0); }
        };
        ExtractIconExW(Environment.ProcessPath!, 0, out _, out _icon, 1);
        _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        fixed (char* name = "QuickStartsTray")
        {
            var info = new WindowClass { Size = (uint)sizeof(WindowClass), Procedure = &Procedure, ClassName = name };
            RegisterClassExW(info);
        }
        _window = CreateWindowExW(0, "QuickStartsTray", "Quick Starts", 0, 0, 0, 0, 0, 0, 0, 0, 0);
        Show(add: true);
        while (GetMessageW(out var message, 0, 0, 0) > 0) DispatchMessageW(message);
        var data = Data();
        Shell_NotifyIconW(2 /* delete */, &data);
    }

    private static IconData Data()
    {
        var data = new IconData { Size = (uint)sizeof(IconData), Window = _window, Id = 1, Flags = 0x1 | 0x2 | 0x4, CallbackMessage = Callback, Icon = _icon };
        var tip = _isPaused() ? "Quick Starts (paused)" : _isControlling() ? "Quick Starts (phone controlling)" : "Quick Starts";
        for (var i = 0; i < tip.Length; i++) data.Tip[i] = tip[i];
        return data;
    }

    /// <summary>Redraws the tip, for a change that did not come from the menu. Safe to call from any thread.</summary>
    public static void Refresh()
    {
        if (_window != 0) Show(add: false);
    }

    private static void Show(bool add)
    {
        var data = Data();
        Shell_NotifyIconW(add ? 0u : 1u, &data);
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nint w, nint l)
    {
        if (message == _taskbarCreated) Show(add: true);   // Explorer restarted
        else if (message == Callback && (uint)l == 0x0203 /* double click */) _choose(Open);
        else if (message == Callback && (uint)l == 0x0205 /* right button up */) Menu();
        return DefWindowProcW(window, message, w, l);
    }

    private static void Menu()
    {
        var menu = CreatePopupMenu();
        AppendMenuW(menu, 0, Open, "Open Quick Starts");
        AppendMenuW(menu, _isControlAllowed() ? 0x8u : 0u, AllowControl, "Allow the mouse and keyboard");
        AppendMenuW(menu, _isPaused() ? 0x8u /* checked */ : 0u, Pause, "Pause phone access");
        AppendMenuW(menu, 0x800 /* separator */, 0, null);
        AppendMenuW(menu, 0, Exit, "Exit");
        GetCursorPos(out var at);
        SetForegroundWindow(_window);   // so the menu closes when clicking elsewhere
        var choice = TrackPopupMenu(menu, 0x0100 /* return the choice */, at.X, at.Y, 0, _window, 0);
        DestroyMenu(menu);
        if (choice != 0)
        {
            _choose(choice);
            Show(add: false);
        }
    }
}
