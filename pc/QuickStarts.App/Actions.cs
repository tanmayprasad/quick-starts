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
    private static readonly string[] Protected = ["explorer", "applicationframehost", "QuickStarts", "QuickStarts.Agent", "QuickStarts.Service"];

    private List<OpenWindow> WindowsOf(AppEntryInfo app, List<OpenWindow> open) =>
        open.Where(w => AppMatcher.Matches(app.ParsingName, app.Target, w.WindowAppId, w.ProcessAppId, w.ExePath, app.ProcessName)).ToList();

    public HashSet<string> Running(bool refresh = true)
    {
        var open = Windows.List();
        return catalogue.Entries(refresh).Where(e => WindowsOf(e.Value, open).Count > 0).Select(e => e.Key).ToHashSet();
    }

    /// <summary>
    /// The apps open with a window, and the apps that run with none (the tray). The first are noted as used just now. An app only
    /// counts as in the tray when it is a desktop program of this user's, outside the Windows folder (see <see cref="BackgroundRules"/>).
    /// </summary>
    public (HashSet<string> Running, HashSet<string> Background) Activity(bool refresh = true)
    {
        var open = Windows.List();
        var entries = catalogue.Entries(refresh);
        var running = entries.Where(e => WindowsOf(e.Value, open).Count > 0).Select(e => e.Key).ToHashSet();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var id in running) catalogue.Usage.Touch(id, now);

        var background = new HashSet<string>();
        var processes = Windows.Processes();
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var session = Process.GetCurrentProcess().SessionId;
        foreach (var (id, app) in entries)
        {
            if (running.Contains(id)) continue;
            foreach (var p in processes)
            {
                if (p.Id == Environment.ProcessId || !AppMatcher.Matches(app.ParsingName, app.Target, "", p.AppId, p.Exe, app.ProcessName)) continue;
                if (!BackgroundRules.Counts(app.Kind, p.Exe, windowsDir) || !IsGraphical(p.Exe) || SessionOf(p.Id) != session) continue;
                background.Add(id);
                break;
            }
        }
        return (running, background);
    }

    private static readonly Dictionary<string, bool> Graphical = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Console programs (python.exe, node.exe) are scripts running, not tray apps; the answer is kept per file.</summary>
    private static bool IsGraphical(string exe)
    {
        lock (Graphical)
        {
            if (!Graphical.TryGetValue(exe, out var graphical)) Graphical[exe] = graphical = BackgroundRules.IsGraphical(exe);
            return graphical;
        }
    }

    private static int SessionOf(uint pid)
    {
        try { using var process = Process.GetProcessById((int)pid); return process.SessionId; }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return -1; }
    }

    public bool IsOpen(string id) => catalogue.Entries(false).TryGetValue(id, out var app) && WindowsOf(app, Windows.List()).Count > 0;

    /// <returns>"started", "focused", "notFocused" (open, but Windows would not bring it forward), or null for an unknown id or a launch Windows rejected.</returns>
    public string? Start(string id)
    {
        if (!catalogue.Entries().TryGetValue(id, out var app)) return null;
        var windows = WindowsOf(app, Windows.List());
        if (windows.Count > 0)
        {
            catalogue.Usage.Touch(id, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            return Windows.Focus(windows[0].Handle) ? "focused" : "notFocused";
        }
        Windows.ClaimForeground();
        var launched = app.Custom is { } custom ? Open(custom) : Launch(app.ParsingName);
        if (launched) catalogue.Usage.Touch(id, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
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

    /// <returns>"closed", "stillOpen", "elevated", "notRunning", "gameRunning", or null for an unknown id.</returns>
    public string? Close(string id, bool force)
    {
        if (!catalogue.Entries().TryGetValue(id, out var app)) return null;
        var windows = WindowsOf(app, Windows.List());
        // Quitting Steam would take a running game with it.
        if (app.Quit && !force && IsSteam(app) && SteamGameRunning() && ProcessesOf(app).Count > 0) return "gameRunning";
        // An app already in the tray has no window left to close, only the program to quit.
        if (windows.Count == 0) return app.Quit && ProcessesOf(app).Count > 0 ? Quit(app) : "notRunning";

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
            // Only once every window has gone: one asking about unsaved work keeps the program running.
            if (WindowsOf(app, Windows.List()).Count == 0) return app.Quit ? Quit(app) : "closed";
        }
        return "stillOpen";
    }

    private static List<uint> ProcessesOf(AppEntryInfo app) => Windows.Processes()
        .Where(p => p.Id != Environment.ProcessId && AppMatcher.Matches(app.ParsingName, app.Target, "", p.AppId, p.Exe, app.ProcessName))
        .Select(p => p.Id).ToList();

    private static bool IsSteam(AppEntryInfo app) => Path.GetFileName(app.Target).Equals("steam.exe", StringComparison.OrdinalIgnoreCase);

    private static bool SteamGameRunning() =>
        Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "RunningAppID", 0) is int id && id != 0;

    private static bool Exited(AppEntryInfo app, TimeSpan within)
    {
        var waited = Stopwatch.StartNew();
        while (ProcessesOf(app).Count > 0)
        {
            if (waited.Elapsed > within) return false;
            Thread.Sleep(250);
        }
        return true;
    }

    /// <summary>Ends what closing the window left running. Only the app's own processes: what it started stays open.</summary>
    private static string Quit(AppEntryInfo app)
    {
        if (IsSteam(app))
        {
            // Steam has a polite way out, which lets it save its state.
            if (!Open(new CustomApp("", "", app.Target, "-shutdown"))) return "stillOpen";
            return Exited(app, TimeSpan.FromSeconds(20)) ? "closed" : "stillOpen";
        }
        // Give it a moment to leave by itself before ending it.
        if (Exited(app, TimeSpan.FromSeconds(2))) return "closed";
        var refused = false;
        foreach (var pid in ProcessesOf(app)) refused |= !Kill(pid, tree: false);
        if (Exited(app, TimeSpan.FromSeconds(3))) return "closed";
        return refused ? "elevated" : "stillOpen";
    }

    private static bool Kill(uint pid, bool tree = true)
    {
        try
        {
            using var process = Process.GetProcessById((int)pid);
            if (!Protected.Contains(process.ProcessName, StringComparer.OrdinalIgnoreCase)) process.Kill(entireProcessTree: tree);
            return true;
        }
        catch (ArgumentException) { return true; }   // already gone
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or AggregateException) { return false; }
    }
}
