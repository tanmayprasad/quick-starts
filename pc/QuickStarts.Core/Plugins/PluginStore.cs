using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuickStarts.Core.Plugins;

public sealed record PluginInfo(PluginManifest Manifest, string Folder, bool Enabled, bool Intact);

/// <summary>
/// The installed plugins. A plugin runs with the user's rights, so it is installed only from the PC, and the hash of
/// every file is recorded: a plugin whose files changed is not run until it is installed again.
/// </summary>
public sealed partial class PluginStore(string dataDir)
{
    public const int ApiVersion = 1;
    public const string RegistryName = "plugins.json";
    private const long MaxUnpacked = 200 * 1024 * 1024;

    private readonly string _root = Path.Combine(dataDir, "plugins");
    private readonly string _registry = Path.Combine(dataDir, RegistryName);

    [GeneratedRegex(@"^[a-z0-9]+([.-][a-z0-9]+)*$")]
    private static partial Regex IdPattern();

    /// <returns>A message for the user, or null when the manifest is usable.</returns>
    public static string? Check(PluginManifest m, string folder)
    {
        if (m.Id is null || !IdPattern().IsMatch(m.Id) || m.Id.Length > 60) return "The plugin's id is not valid.";
        if (string.IsNullOrWhiteSpace(m.Name) || string.IsNullOrWhiteSpace(m.Publisher) || string.IsNullOrWhiteSpace(m.Version))
            return "The plugin does not say its name, publisher and version.";
        if (m.ApiVersion != ApiVersion) return $"The plugin was made for plugin version {m.ApiVersion}; this PC supports {ApiVersion}.";
        if (m.Matches is not { Count: > 0 }) return "The plugin does not say which apps it is for.";
        if (string.IsNullOrWhiteSpace(m.Run) || Inside(folder, m.Run) is not { } program || !File.Exists(program))
            return "The plugin's program is missing.";
        return null;
    }

    /// <summary>The full path of a relative one, or null when it would leave the folder.</summary>
    private static string? Inside(string folder, string relative)
    {
        var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, relative));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    /// <summary>Reads a package without installing it, so the user can see what it is first.</summary>
    public static (PluginManifest? Manifest, string? Problem) Inspect(string package)
    {
        try
        {
            using var zip = ZipFile.OpenRead(package);
            var entry = zip.GetEntry("manifest.json");
            if (entry == null || entry.Length > 64 * 1024) return (null, "This is not a Quick Starts plugin: it has no manifest.json.");
            using var stream = entry.Open();
            var manifest = JsonSerializer.Deserialize(stream, Json.Default.PluginManifest);
            return manifest == null ? (null, "The manifest is empty.") : (manifest, null);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            return (null, "The file could not be read as a plugin package.");
        }
    }

    /// <returns>A message for the user, or null when installed (enabled).</returns>
    public string? Install(string package)
    {
        var (manifest, problem) = Inspect(package);
        if (manifest == null) return problem;
        if (manifest.Id is null || !IdPattern().IsMatch(manifest.Id)) return "The plugin's id is not valid.";

        var staging = Path.Combine(_root, ".staging");
        try
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            Directory.CreateDirectory(staging);
            using (var zip = ZipFile.OpenRead(package))
            {
                if (zip.Entries.Sum(e => e.Length) > MaxUnpacked) return "The plugin is too large.";
                foreach (var entry in zip.Entries.Where(e => e.Name.Length > 0))
                {
                    if (Inside(staging, entry.FullName) is not { } target) return "The package tries to write outside its folder.";
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    entry.ExtractToFile(target, overwrite: true);
                }
            }
            if (Check(manifest, staging) is { } wrong) return wrong;

            var folder = Path.Combine(_root, manifest.Id);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.Move(staging, folder);
            var list = Read().Where(p => p.Id != manifest.Id).Append(new InstalledPlugin(manifest.Id, true, Hashes(folder))).ToList();
            Write(list);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return "Could not install: " + e.Message;
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
            catch (IOException) { }
        }
    }

    public void SetEnabled(string id, bool enabled) => Write(Read().Select(p => p.Id == id ? p with { Enabled = enabled } : p).ToList());

    public void Remove(string id)
    {
        if (!IdPattern().IsMatch(id)) return;
        Write(Read().Where(p => p.Id != id).ToList());
        var folder = Path.Combine(_root, id);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    public List<PluginInfo> List()
    {
        var result = new List<PluginInfo>();
        foreach (var installed in Read())
        {
            if (!IdPattern().IsMatch(installed.Id)) continue;
            var folder = Path.Combine(_root, installed.Id);
            try
            {
                var manifest = DataDir.Load(Path.Combine(folder, "manifest.json"), Json.Default.PluginManifest);
                if (manifest == null || Check(manifest, folder) != null) continue;
                var intact = Hashes(folder).OrderBy(f => f.Key).SequenceEqual(installed.Files.OrderBy(f => f.Key));
                result.Add(new PluginInfo(manifest, folder, installed.Enabled, intact));
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        }
        return result;
    }

    private static Dictionary<string, string> Hashes(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(
            f => Path.GetRelativePath(folder, f).Replace('\\', '/'),
            f => { using var stream = File.OpenRead(f); return Convert.ToHexString(SHA256.HashData(stream)); });

    private List<InstalledPlugin> Read()
    {
        try { return DataDir.Load(_registry, Json.Default.ListInstalledPlugin) ?? []; }
        catch (Exception e) when (e is IOException or JsonException) { return []; }
    }

    private void Write(List<InstalledPlugin> list)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_registry)!);
        DataDir.Save(_registry, list, Json.Default.ListInstalledPlugin);
    }
}
