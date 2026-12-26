namespace QuickStarts.Core;

/// <summary>
/// Which kind of app something is, so the phone can offer Games, Browsers and so on as filters.
/// A guess from the name, the program and where it lives; the user can correct any app in the manager.
/// </summary>
public static class AppCategories
{
    public const string Other = "other";

    /// <summary>The ids the phone knows, in the order its chips appear, and the names shown in the manager.</summary>
    public static readonly IReadOnlyList<(string Id, string Name)> All =
    [
        ("games", "Games"), ("browsers", "Browsers"), ("media", "Media"), ("chat", "Chat"),
        ("dev", "Dev"), ("office", "Office"), ("tools", "Tools"), (Other, "Other"),
    ];

    public static bool IsKnown(string? id) => All.Any(c => c.Id == id);

    public static string NameOf(string id) => All.FirstOrDefault(c => c.Id == id).Name ?? "Other";

    private static readonly (string Category, string[] Programs, string[] Words)[] Rules =
    [
        ("browsers", ["chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "iexplore", "arc", "tor"], ["browser", "chrome", "firefox", "edge"]),
        ("chat", ["discord", "slack", "ms-teams", "teams", "telegram", "whatsapp", "signal", "zoom", "skype", "element", "viber"], ["discord", "slack", "teams", "telegram", "whatsapp", "zoom", "skype"]),
        ("media", ["spotify", "vlc", "itunes", "wmplayer", "obs64", "obs32", "plex", "kodi", "audacity", "resolve", "premiere", "photoshop", "mpc-hc64", "potplayermini64"],
            ["spotify", "music", "video", "photos", "player", "media", "netflix", "youtube", "podcast", "camera"]),
        ("dev", ["code", "devenv", "rider64", "idea64", "pycharm64", "webstorm64", "studio64", "githubdesktop", "docker desktop", "postman", "cmd", "powershell", "pwsh", "wt", "windowsterminal"],
            ["visual studio", "vs code", "terminal", "command prompt", "powershell", "github", "git ", "docker", "android studio", "intellij", "pycharm", "postman"]),
        ("office", ["winword", "excel", "powerpnt", "outlook", "onenote", "acrord32", "acrobat", "soffice", "notion", "obsidian"],
            ["word", "excel", "powerpoint", "outlook", "onenote", "acrobat", "libreoffice", "office", "notion", "obsidian", "pdf"]),
        ("tools", ["calc", "calculator", "notepad", "mspaint", "snippingtool", "taskmgr", "control", "explorer", "regedit", "7zfm", "winrar", "charmap", "magnify"],
            ["calculator", "notepad", "paint", "snipping", "task manager", "control panel", "settings", "file explorer", "7-zip", "winrar", "clock", "recorder", "sticky"]),
    ];

    private static readonly string[] GameLaunchers =
        ["steam", "epicgameslauncher", "galaxyclient", "battle.net", "origin", "eadesktop", "ubisoftconnect", "upc", "xboxapp", "riotclientservices", "leagueclient", "gamingapp"];

    private static readonly string[] GamePaths =
        ["\\steamapps\\", "\\epic games\\", "\\gog galaxy\\games\\", "\\riot games\\", "\\ubisoft\\", "\\origin games\\", "\\ea games\\", "\\xboxgames\\", "\\battle.net\\"];

    // The Start menu folder an app's shortcut sits in ("Steam", "Accessories", "Microsoft Office Tools").
    // Used last: the name and program are better evidence, but a folder names what the publisher thinks it is.
    private static readonly (string Category, string[] Words)[] FolderRules =
    [
        ("games", ["game", "steam", "epic", "rockstar", "origin", "ubisoft", "battle.net", "gog", "riot", "xbox", "faceit"]),
        ("office", ["office", "libreoffice"]),
        ("dev", ["visual studio", "python", "git", "node.js", "java", "android studio", "docker", "jetbrains", "anaconda", "windows kits", "sdk"]),
        ("media", ["obs", "videolan", "audio", "music", "video", "photo"]),
        ("chat", ["discord", "slack", "telegram", "whatsapp", "zoom"]),
        ("tools", ["accessories", "accessibility", "administrative", "system tools", "windows tools", "maintenance", "powershell", "winrar", "7-zip", "utilities"]),
    ];

    /// <summary>One of <see cref="All"/>'s ids; "other" when nothing fits.</summary>
    /// <param name="folder">The Start menu folder holding the app's shortcut, or empty when it sits at the top.</param>
    public static string Classify(string name, string target, string parsingName = "", string folder = "")
    {
        var lowerName = name.ToLowerInvariant();
        var lowerTarget = target.ToLowerInvariant();
        var program = Path.GetFileNameWithoutExtension(lowerTarget);

        // Games first: a game's own shortcut is the easiest to recognise, and its launcher is not a "tool".
        if (lowerTarget.StartsWith("steam://", StringComparison.Ordinal) || lowerTarget.StartsWith("com.epicgames.launcher://", StringComparison.Ordinal)) return "games";
        if (GamePaths.Any(lowerTarget.Contains)) return "games";
        if (GameLaunchers.Contains(program) || lowerName.Contains("game") || lowerName.Contains("steam") || lowerName.Contains("epic games")) return "games";

        // By program name first (exact), then by words in the name.
        foreach (var (category, programs, _) in Rules)
            if (programs.Contains(program)) return category;
        foreach (var (category, _, words) in Rules)
            if (words.Any(w => ContainsWord(lowerName, w))) return category;
        if (parsingName.Contains("Xbox", StringComparison.OrdinalIgnoreCase)) return "games";
        var lowerFolder = folder.ToLowerInvariant();
        if (lowerFolder.Length > 0)
            foreach (var (category, words) in FolderRules)
                if (words.Any(w => ContainsWord(lowerFolder, w))) return category;
        return Other;
    }

    // "paint" matches "Paint" and "Paint 3D" but a short word must not match inside a longer one ("arc" in "search").
    private static bool ContainsWord(string text, string word)
    {
        for (var at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.Ordinal))
        {
            var before = at == 0 || !char.IsLetter(text[at - 1]);
            var end = at + word.Length;
            var after = end >= text.Length || !char.IsLetter(text[end]);
            if (before && after) return true;
        }
        return false;
    }
}
