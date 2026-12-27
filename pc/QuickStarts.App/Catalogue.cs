using System.Diagnostics;
using QuickStarts.Core;
using QuickStarts.Core.Plugins;

namespace QuickStarts.App;

/// <summary>How to start and recognise an app. Never leaves the PC.</summary>
public sealed record AppEntryInfo(string ParsingName, string Target, CustomApp? Custom = null, string ProcessName = "", bool Quit = false, string Kind = "");

/// <summary>The apps the scan helper found, with the user's changes on top.</summary>
public sealed class Catalogue(string dataDir, PluginHost plugins)
{
    private readonly object _gate = new();
    private readonly string _pinPath = Path.Combine(dataDir, "pins.txt");
    private HashSet<string>? _pins;
    private ScanResult? _scan;
    private Customizations _user = Customizations.Empty;
    private readonly AppUsage _usage = new(dataDir);
    private Dictionary<string, long> _windowsUsed = [];
    private long _windowsUsedAt;

    /// <summary>When each app was last started from the phone or seen open.</summary>
    public AppUsage Usage => _usage;

    /// <summary>What Windows itself remembers about when programs were last run, read at most once a minute.</summary>
    private Dictionary<string, long> WindowsUsed()
    {
        var now = Environment.TickCount64;
        if (_windowsUsedAt == 0 || now - _windowsUsedAt > 60_000) { _windowsUsed = UserAssist.Read(); _windowsUsedAt = now; }
        return _windowsUsed;
    }

    private HashSet<string> Pins => _pins ??= File.Exists(_pinPath) ? [.. File.ReadAllLines(_pinPath)] : [];

    /// <summary>Scans again only when the Start menu, the installed packages or the user's changes differ.</summary>
    public void Refresh(bool force = false)
    {
        lock (_gate)
        {
            if (force) _scan = null;
            var stamp = Stamp.Compute(dataDir);
            if (_scan?.Stamp == stamp) return;
            var cached = ScanResult.Load(dataDir);
            if (cached?.Stamp != stamp)
            {
                using var scan = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--scan") { UseShellExecute = false });
                if (scan != null && !scan.WaitForExit(TimeSpan.FromSeconds(60))) scan.Kill();
                cached = ScanResult.Load(dataDir) ?? cached;
            }
            _scan = cached;
            _user = Customizations.Load(dataDir);
        }
    }

    private IEnumerable<ScanEntry> Visible() => (_scan?.Apps ?? []).Where(a => !_user.Hidden.Contains(a.Id));

    /// <summary>Hidden apps are absent, so the phone can neither start nor close them.</summary>
    /// <param name="refresh">False reuses the loaded list without looking for changes, for frequent checks.</param>
    public Dictionary<string, AppEntryInfo> Entries(bool refresh = true)
    {
        lock (_gate)
        {
            if (refresh || _scan == null) Refresh();
            return Visible().ToDictionary(a => a.Id, a => new AppEntryInfo(a.ParsingName, a.Target,
                _user.Custom.Find(c => c.Id == a.Id), _user.ProcessNames.GetValueOrDefault(a.Id, ""),
                QuitRules.Applies(_user, a.Id, a.ParsingName, a.Target), a.Kind));
        }
    }

    /// <summary>The list as the phone sees it right now.</summary>
    public List<AppInfo> Snapshot(IReadOnlySet<string> running, IReadOnlySet<string>? background = null)
    {
        lock (_gate)
        {
            Refresh();
            var windowsUsed = WindowsUsed();
            var active = plugins.Active();   // once, not per app: it checks the plugins' files
            return Visible().Select(a => new AppInfo(a.Id, a.Name, a.Kind, a.IconHash, Pins.Contains(a.Id), running.Contains(a.Id),
                active.Any(p => PluginHost.Matches(p.Manifest, Describe(a))),
                CategoryRules.For(_user, a.Id, a.Name, a.Target, a.ParsingName, a.Folder),
                Added: a.Created, LastUsed: Math.Max(_usage.Get(a.Id), UserAssist.ForApp(windowsUsed, a.Name, a.ParsingName, a.Target)),
                Background: background?.Contains(a.Id) == true)).ToList();
        }
    }

    private static PluginApp Describe(ScanEntry a) => new(a.Name, a.ParsingName, a.Target);

    /// <summary>What a plugin is told about a visible app, or null for an unknown or hidden one.</summary>
    public PluginApp? ForPlugin(string id)
    {
        lock (_gate)
        {
            Refresh();
            return Visible().FirstOrDefault(a => a.Id == id) is { } entry ? Describe(entry) : null;
        }
    }

    /// <summary>The groups with the apps the phone may see; a group left with none is not listed.</summary>
    public List<GroupInfo> Groups()
    {
        lock (_gate)
        {
            Refresh();
            var visible = Visible().Select(a => a.Id).ToHashSet();
            return AppGroup.Load(dataDir)
                .Select(g => new GroupInfo(g.Id, g.Name, g.Items.Select(i => i.AppId).Where(visible.Contains).Take(AppGroup.MaxItems).ToList()))
                .Where(g => g.AppIds.Count > 0).ToList();
        }
    }

    public AppGroup? Group(string id) => AppGroup.Load(dataDir).Find(g => g.Id == id);

    /// <summary>The key bar for the phone's Control screen: what the user chose to show in the manager, possibly nothing.</summary>
    public List<ShortcutDef> Shortcuts() => ShortcutStore.Visible(ShortcutStore.Load(dataDir));

    /// <summary>How the phone's Control screen is laid out: the user's grid, or the original screen.</summary>
    public ControlLayout Layout() => ControlLayoutStore.Load(dataDir);

    /// <summary>Changes whenever something the phone shows changes on the PC. Only file times are read.</summary>
    public string Revision() => string.Join('.', new[] { Customizations.FileName, AppGroup.FileName, ScanResult.FileName, "pins.txt", ShortcutStore.FileName, ControlLayoutStore.FileName }
        .Select(f => File.GetLastWriteTimeUtc(Path.Combine(dataDir, f)).Ticks.ToString("x")));

    public bool Pin(string id, bool pinned)
    {
        lock (_gate)
        {
            if (!Visible().Any(a => a.Id == id)) return false;
            if (pinned) Pins.Add(id); else Pins.Remove(id);
            File.WriteAllLines(_pinPath, Pins);
            return true;
        }
    }

    /// <summary>Only ids from the current list are accepted, so a request can never name a file.</summary>
    public byte[]? Icon(string id)
    {
        lock (_gate)
        {
            if (!Visible().Any(a => a.Id == id && a.IconHash.Length > 0)) return null;
        }
        var path = Path.Combine(dataDir, ScanResult.IconFolder, id + ".png");
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }
}
