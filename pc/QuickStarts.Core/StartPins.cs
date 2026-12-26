using System.Text.Json;

namespace QuickStarts.Core;

/// <summary>
/// The apps pinned in the Windows 11 Start menu, from the JSON that <c>Export-StartLayout</c> writes. Windows keeps
/// the real list in a file nobody may read, so this is the supported way to ask for it.
/// </summary>
public static class StartPins
{
    /// <summary>A Start pin: either a shortcut file (desktop app) or a package app id (Store app).</summary>
    public sealed record Pin(string? ShortcutPath, string? PackageAppId);

    /// <summary>The pins in the order Start shows them. An unreadable file gives an empty list.</summary>
    public static List<Pin> Parse(string json)
    {
        var pins = new List<Pin>();
        try
        {
            using var doc = JsonDocument.Parse(json.TrimStart('\uFEFF'));
            if (!doc.RootElement.TryGetProperty("pinnedList", out var list) || list.ValueKind != JsonValueKind.Array) return pins;
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                if (item.TryGetProperty("desktopAppLink", out var link) && link.GetString() is { Length: > 0 } path)
                    pins.Add(new Pin(Environment.ExpandEnvironmentVariables(path), null));
                else if (item.TryGetProperty("packagedAppId", out var id) && id.GetString() is { Length: > 0 } app)
                    pins.Add(new Pin(null, app));
            }
        }
        catch (JsonException) { }
        return pins;
    }

    /// <summary>
    /// The ids of the scanned apps that Start has pinned, in Start's order, without repeats. A Store app matches by its
    /// package id; a desktop app by the name of its shortcut, which is also the name the scan lists it under.
    /// </summary>
    public static List<string> Match(IEnumerable<Pin> pins, IReadOnlyList<ScanEntry> apps)
    {
        var byParsing = apps.GroupBy(a => a.ParsingName, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
        var byName = apps.Where(a => a.Kind != "custom").GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
        var ids = new List<string>();
        foreach (var pin in pins)
        {
            string? id = null;
            if (pin.PackageAppId != null) byParsing.TryGetValue(pin.PackageAppId, out id);
            else if (pin.ShortcutPath != null) byName.TryGetValue(Path.GetFileNameWithoutExtension(pin.ShortcutPath), out id);
            if (id != null && !ids.Contains(id)) ids.Add(id);
        }
        return ids;
    }
}
