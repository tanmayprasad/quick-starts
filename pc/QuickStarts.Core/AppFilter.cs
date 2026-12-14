namespace QuickStarts.Core;

/// <summary>Drops the entries of the Applications folder that are not apps: uninstallers, help files and web links.</summary>
public static class AppFilter
{
    /// <summary>The icon file named by an internet shortcut (.url), keyed by its address. Game launchers use these.</summary>
    public static (string Url, string IconFile)? ShortcutIcon(IEnumerable<string> lines)
    {
        string? url = null, icon = null;
        foreach (var line in lines)
        {
            if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) url = line[4..].Trim();
            else if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase)) icon = line[9..].Trim();
        }
        return string.IsNullOrEmpty(url) || string.IsNullOrEmpty(icon) ? null : (url, icon);
    }

    private static readonly string[] Documents = [".chm", ".htm", ".html", ".pdf", ".txt", ".url", ".rtf", ".md"];
    private static readonly string[] Endings = [" help", " documentation", " website", " web site", " readme", " release notes", " manual"];

    public static bool IsApp(string name, string parsingName)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(parsingName)) return false;
        if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)) return false;
        if (parsingName.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            parsingName.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return false;
        if (Documents.Any(e => parsingName.EndsWith(e, StringComparison.OrdinalIgnoreCase))) return false;
        if (parsingName.Contains('!')) return true;   // Store apps are apps, whatever they are called ("Get Help")
        return !Endings.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase));
    }
}
