using System.Security.Cryptography;
using System.Text;
using QuickStarts.Core;

namespace QuickStarts.App;

/// <summary>
/// Lists the apps and draws their icons. Runs in a separate short-lived process (<c>QuickStarts.exe --scan</c>):
/// reading icons loads many shell libraries, which the background program then never has to carry.
/// </summary>
public static class Scanner
{
    private const int IconSize = 96;

    public static string IdFor(string parsingName) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(parsingName.ToLowerInvariant())))[..16];

    public static void Run(string dataDir)
    {
        var stamp = Stamp.Compute(dataDir);   // before reading, so a change during the scan is seen next time
        var icons = Path.Combine(dataDir, ScanResult.IconFolder);
        Directory.CreateDirectory(icons);

        var found = new Dictionary<string, ScanEntry>();
        var seen = new HashSet<(string, string)>();
        var shortcutIcons = ShortcutIcons();
        var folders = StartFolders();
        foreach (var entry in Shell.Apps())
        {
            if (!AppFilter.IsApp(entry.Name, entry.Id)) continue;
            // Two entries with one name that start the same program are one app.
            var target = Shell.Target(entry.Item);
            if (target.Length > 0 && !seen.Add((entry.Name.ToLowerInvariant(), target.ToLowerInvariant()))) continue;
            var id = IdFor(entry.Id);
            var item = shortcutIcons.TryGetValue(entry.Id, out var file) && Shell.Item(file) is { } own ? own : entry.Item;
            found[id] = new ScanEntry(id, entry.Name, entry.Id.Contains('!') ? "store" : "desktop", CacheIcon(icons, id, item), entry.Id, target,
                folders.GetValueOrDefault(entry.Name, ""), CreatedOf(shortcutIcons.GetValueOrDefault(entry.Id), target));
        }

        foreach (var custom in Customizations.Load(dataDir).Custom)
        {
            var item = Shell.Item(custom.Path);
            var shortcutTarget = item == null ? "" : Shell.Target(item);
            found[custom.Id] = new ScanEntry(custom.Id, custom.Name, "custom", item == null ? "" : CacheIcon(icons, custom.Id, item),
                AppMatcher.CustomPrefix + custom.Id, shortcutTarget.Length > 0 ? shortcutTarget : custom.Path, "",
                custom.Added > 0 ? custom.Added : CreatedOf(null, custom.Path));
        }

        new ScanResult(stamp, found.Values.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList()).Save(dataDir);
    }

    /// <summary>When the app was created: its Start-menu shortcut, else its program file. Unix seconds, 0 when neither is known.</summary>
    private static long CreatedOf(string? shortcut, string target)
    {
        foreach (var path in new[] { shortcut ?? "", target })
        {
            try
            {
                if (path.Length > 0 && File.Exists(path)) return new DateTimeOffset(File.GetCreationTimeUtc(path)).ToUnixTimeSeconds();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return 0;
    }

    private static string CacheIcon(string folder, string id, IShellItem item)
    {
        var path = Path.Combine(folder, id + ".png");
        var png = File.Exists(path) ? File.ReadAllBytes(path) : Icons.Png(item, IconSize);
        if (png == null) return "";
        if (!File.Exists(path)) File.WriteAllBytes(path, png);
        return Convert.ToHexStringLower(SHA256.HashData(png))[..16];
    }

    /// <summary>
    /// The Start menu folder each shortcut sits in, by shortcut name; shortcuts at the top have none. If two folders hold
    /// the same name the first found wins.
    /// </summary>
    private static Dictionary<string, string> StartFolders()
    {
        var folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var special in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu })
        {
            var root = Path.Combine(Environment.GetFolderPath(special), "Programs");
            if (!Directory.Exists(root)) continue;
            foreach (var path in Directory.EnumerateFiles(root, "*.*", options))
            {
                if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) continue;
                var relative = Path.GetRelativePath(root, path);
                var first = relative.Split(Path.DirectorySeparatorChar)[0];
                if (first == relative) continue;   // not in a folder
                folders.TryAdd(Path.GetFileNameWithoutExtension(path), first);
            }
        }
        return folders;
    }

    /// <summary>The shell draws a blank page for address shortcuts, so take the icon their .url file names.</summary>
    private static Dictionary<string, string> ShortcutIcons()
    {
        var icons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var special in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu })
        {
            var folder = Environment.GetFolderPath(special);
            if (!Directory.Exists(folder)) continue;
            foreach (var path in Directory.EnumerateFiles(folder, "*.url", options))
            {
                try
                {
                    if (AppFilter.ShortcutIcon(File.ReadLines(path)) is { } link && File.Exists(link.IconFile))
                        icons[link.Url] = link.IconFile;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        return icons;
    }
}
