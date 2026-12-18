using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace QuickStarts.App;

public sealed record OpenWindow(nint Handle, uint ProcessId, string WindowAppId, string ProcessAppId, string ExePath);

[StructLayout(LayoutKind.Sequential)]
public struct PropVariant
{
    public ushort Type, R1, R2, R3;
    public nint Value, Extra;
}

[GeneratedComInterface, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
public partial interface IPropertyStore
{
    [PreserveSig] int GetCount(out uint count);
    [PreserveSig] int GetAt(uint index, out PropertyKey key);
    [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
}

/// <summary>A keyboard INPUT, padded to the size of the native union.</summary>
[StructLayout(LayoutKind.Explicit, Size = 40)]
public struct KeyInput
{
    [FieldOffset(0)] public uint Type;      // 1 = keyboard
    [FieldOffset(8)] public ushort Key;
    [FieldOffset(12)] public uint Flags;
}

/// <summary>The open top-level windows a user would see on the taskbar, and what can be done with them.</summary>
public static unsafe partial class Windows
{
    private static readonly StrategyBasedComWrappers Com = new();
    private static readonly PropertyKey AppIdKey = new() { Format = new Guid("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"), Id = 5 };

    [LibraryImport("user32.dll")] private static partial int EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint state);
    [LibraryImport("user32.dll")] private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32.dll")] private static partial int IsIconic(nint window);
    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static partial nint GetWindowLongPtr(nint window, int index);
    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextLengthW")] private static partial int GetWindowTextLength(nint window);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint window, out uint processId);
    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)] private static partial int PostMessage(nint window, uint message, nint w, nint l);
    [LibraryImport("user32.dll")] private static partial int ShowWindow(nint window, int command);
    [LibraryImport("user32.dll")] private static partial int SetForegroundWindow(nint window);
    [LibraryImport("user32.dll")] private static partial nint GetForegroundWindow();
    [LibraryImport("user32.dll")] private static partial int BringWindowToTop(nint window);
    [LibraryImport("user32.dll")] private static partial int AllowSetForegroundWindow(int processId);
    [LibraryImport("user32.dll")] private static partial int AttachThreadInput(uint from, uint to, int attach);
    [LibraryImport("user32.dll")] private static partial uint SendInput(uint count, KeyInput* inputs, int size);
    [LibraryImport("kernel32.dll")] private static partial uint GetCurrentThreadId();
    [LibraryImport("dwmapi.dll")] private static partial int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
    [LibraryImport("shell32.dll")] private static partial int SHGetPropertyStoreForWindow(nint window, in Guid riid, out nint store);
    [LibraryImport("ole32.dll")] private static partial int PropVariantClear(ref PropVariant value);
    [LibraryImport("kernel32.dll")] private static partial nint OpenProcess(uint access, int inherit, uint id);
    [LibraryImport("kernel32.dll")] private static partial int CloseHandle(nint handle);
    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")] private static partial int QueryFullProcessImageName(nint process, uint flags, char* path, ref uint length);
    [LibraryImport("kernel32.dll")] private static partial int GetApplicationUserModelId(nint process, ref uint length, char* id);

    [UnmanagedCallersOnly]
    private static int Collect(nint window, nint state)
    {
        ((List<nint>)GCHandle.FromIntPtr(state).Target!).Add(window);
        return 1;
    }

    public static List<OpenWindow> List()
    {
        var handles = new List<nint>();
        var state = GCHandle.Alloc(handles);
        try { EnumWindows(&Collect, GCHandle.ToIntPtr(state)); }
        finally { state.Free(); }

        var processes = new Dictionary<uint, (string AppId, string Exe)>();
        var result = new List<OpenWindow>();
        foreach (var window in handles)
        {
            if (!OnTaskbar(window)) continue;
            GetWindowThreadProcessId(window, out var pid);
            if (!processes.TryGetValue(pid, out var process)) processes[pid] = process = Describe(pid);
            result.Add(new OpenWindow(window, pid, AppId(window), process.AppId, process.Exe));
        }
        return result;
    }

    /// <summary>Every process that can be looked at, with or without a window.</summary>
    public static List<(uint Id, string AppId, string Exe)> Processes()
    {
        var result = new List<(uint, string, string)>();
        foreach (var process in System.Diagnostics.Process.GetProcesses())
        {
            using (process)
            {
                var (appId, exe) = Describe((uint)process.Id);
                if (exe.Length > 0) result.Add(((uint)process.Id, appId, exe));
            }
        }
        return result;
    }

    private static bool OnTaskbar(nint window)
    {
        const int exStyle = -20;
        const long toolWindow = 0x80;
        const int cloaked = 14;   // hidden by the system, e.g. suspended Store apps and other virtual desktops
        if (IsWindowVisible(window) == 0 || GetWindowTextLength(window) == 0) return false;
        if ((GetWindowLongPtr(window, exStyle) & (nint)toolWindow) != 0) return false;
        return DwmGetWindowAttribute(window, cloaked, out var hidden, sizeof(int)) != 0 || hidden == 0;
    }

    private static string AppId(nint window)
    {
        if (SHGetPropertyStoreForWindow(window, typeof(IPropertyStore).GUID, out var p) != 0) return "";
        try
        {
            var store = (IPropertyStore)Com.GetOrCreateObjectForComInstance(p, CreateObjectFlags.None);
            if (store.GetValue(AppIdKey, out var value) != 0) return "";
            try { return value.Type == 31 /* VT_LPWSTR */ ? Marshal.PtrToStringUni(value.Value) ?? "" : ""; }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.Release(p); }
    }

    private static (string AppId, string Exe) Describe(uint pid)
    {
        const uint queryLimited = 0x1000;
        var process = OpenProcess(queryLimited, 0, pid);
        if (process == 0) return ("", "");
        try
        {
            var buffer = stackalloc char[1024];
            uint length = 1024;
            var exe = QueryFullProcessImageName(process, 0, buffer, ref length) != 0 ? new string(buffer, 0, (int)length) : "";
            length = 1024;
            var appId = GetApplicationUserModelId(process, ref length, buffer) == 0 ? new string(buffer) : "";
            return (appId, exe);
        }
        finally { CloseHandle(process); }
    }

    /// <summary>
    /// Windows only lets the program that received the latest input change the front window; others just blink in the
    /// taskbar. Sending a key that does nothing makes that program us. Also needed before launching an app, so the new
    /// window may come to the front.
    /// </summary>
    public static void ClaimForeground()
    {
        const ushort unassigned = 0xE8;
        var keys = stackalloc KeyInput[2];
        keys[0] = new KeyInput { Type = 1, Key = unassigned };
        keys[1] = new KeyInput { Type = 1, Key = unassigned, Flags = 0x0002 /* key up */ };
        SendInput(2, keys, sizeof(KeyInput));
        AllowSetForegroundWindow(-1);
    }

    /// <returns>Whether the window's program really is in front afterwards.</returns>
    public static bool Focus(nint window)
    {
        if (IsIconic(window) != 0) ShowWindow(window, 9 /* restore */);
        ClaimForeground();
        SetForegroundWindow(window);
        if (IsInFront(window)) return true;

        // Second try: borrow the input queue of whatever is in front now.
        var front = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var mine = GetCurrentThreadId();
        var attached = front != 0 && AttachThreadInput(mine, front, 1) != 0;
        BringWindowToTop(window);
        SetForegroundWindow(window);
        if (attached) AttachThreadInput(mine, front, 0);
        return IsInFront(window);
    }

    private static bool IsInFront(nint window)
    {
        GetWindowThreadProcessId(window, out var wanted);
        for (var i = 0; i < 10; i++)
        {
            var front = GetForegroundWindow();
            GetWindowThreadProcessId(front, out var actual);
            if (front == window || (front != 0 && actual == wanted)) return true;   // or a dialog of the same program
            Thread.Sleep(50);
        }
        return false;
    }

    /// <summary>Asks the window to close, as clicking its X would. False when it runs as administrator and refuses.</summary>
    public static bool RequestClose(nint window) =>
        PostMessage(window, 0x0010 /* WM_CLOSE */, 0, 0) != 0 || Marshal.GetLastPInvokeError() != 5 /* access denied */;
}
