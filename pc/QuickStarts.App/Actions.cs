using System.Diagnostics;
using System.Runtime.InteropServices;
using QuickStarts.Core;

namespace QuickStarts.App;

/// <summary>Start, bring to front and close. Callers name apps by catalogue id only.</summary>
public sealed partial class Actions(Catalogue catalogue)
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ShellExecuteInfo
    {
        public int Size;
        public uint Mask;
        public nint Window, Verb, File, Parameters, Directory;
        public int Show;
        public nint Instance, IdList, Class, ClassKey;
        public uint HotKey;
        public nint Icon, Process;
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string name, nint context, out nint idList, uint attributesIn, out uint attributesOut);

    [LibraryImport("shell32.dll", EntryPoint = "ShellExecuteExW")]
    private static partial int ShellExecuteEx(ref ShellExecuteInfo info);

    /// <summary>Never force-closed: closing these would take the desktop or other apps' windows with them.</summary>
    private static readonly string[] Protected = ["explorer", "applicationframehost", "QuickStarts.Agent", "QuickStarts.Service"];

    private List<OpenWindow> WindowsOf(AppEntryInfo app, List<OpenWindow> open) =>
        open.Where(w => AppMatcher.Matches(app.ParsingName, app.Target, w.WindowAppId, w.ProcessAppId, w.ExePath, app.ProcessName)).ToList();

    public HashSet<string> Running(bool refresh = true)
    {
        var open = Windows.List();
        return catalogue.Entries(refresh).Where(e => WindowsOf(e.Value, open).Count > 0).Select(e => e.Key).ToHashSet();
    }

    /// <returns>"started", "focused", "notFocused" (open, but Windows would not bring it forward), or null for an unknown id or a launch Windows rejected.</returns>
    public string? Start(string id)
    {
        if (!catalogue.Entries().TryGetValue(id, out var app)) return null;
        var windows = WindowsOf(app, Windows.List());
        if (windows.Count > 0) return Windows.Focus(windows[0].Handle) ? "focused" : "notFocused";
        Windows.ClaimForeground();
        var launched = app.Custom is { } custom ? Open(custom) : Launch(app.ParsingName);
        return launched ? "started" : null;
    }

    private static bool Launch(string parsingName)
    {
        // Address shortcuts (game launchers) open as addresses; everything else through its Applications folder entry,
        // which starts desktop and Store apps alike.
        var name = parsingName.Contains("://") ? parsingName : @"shell:AppsFolder\" + parsingName;
        if (SHParseDisplayName(name, 0, out var idList, 0, out _) != 0) return parsingName.Contains("://") && LaunchAddress(parsingName);
        try
        {
            const uint useIdList = 0x4, noErrorUi = 0x400;
            var info = new ShellExecuteInfo { Size = Marshal.SizeOf<ShellExecuteInfo>(), Mask = useIdList | noErrorUi, IdList = idList, Show = 1 };
            return ShellExecuteEx(ref info) != 0;
        }
        finally { Marshal.FreeCoTaskMem(idList); }
    }

    private static bool LaunchAddress(string address) => Open(new CustomApp("", "", address));

    /// <summary>Opens a program, shortcut, file, folder or address, as double-clicking it would.</summary>
    private static bool Open(CustomApp app)
    {
        try
        {
            var folder = app.WorkingDirectory.Length > 0 ? app.WorkingDirectory
                : File.Exists(app.Path) ? Path.GetDirectoryName(app.Path)! : "";
            Process.Start(new ProcessStartInfo(app.Path, app.Arguments) { UseShellExecute = true, WorkingDirectory = folder })?.Dispose();
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return false; }
    }

    /// <returns>"closed", "stillOpen", "elevated", "notRunning", or null for an unknown id.</returns>
    public string? Close(string id, bool force)
    {
        if (!catalogue.Entries().TryGetValue(id, out var app)) return null;
        var windows = WindowsOf(app, Windows.List());
        if (windows.Count == 0) return "notRunning";

        if (force)
        {
            foreach (var pid in windows.Select(w => w.ProcessId).Distinct())
                if (!Kill(pid)) return "elevated";
        }
        else
        {
            var refused = false;
            foreach (var window in windows) refused |= !Windows.RequestClose(window.Handle);
            if (refused) return "elevated";
        }

        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < TimeSpan.FromSeconds(4))
        {
            Thread.Sleep(200);
            if (WindowsOf(app, Windows.List()).Count == 0) return "closed";
        }
        return "stillOpen";
    }

    private static bool Kill(uint pid)
    {
        try
        {
            using var process = Process.GetProcessById((int)pid);
            if (!Protected.Contains(process.ProcessName, StringComparer.OrdinalIgnoreCase)) process.Kill(entireProcessTree: true);
            return true;
        }
        catch (ArgumentException) { return true; }   // already gone
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or AggregateException) { return false; }
    }
}
