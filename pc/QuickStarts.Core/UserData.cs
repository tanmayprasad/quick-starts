namespace QuickStarts.Core;

/// <summary>An app the user added on the PC. The phone only ever learns its id and name.</summary>
public sealed record CustomApp(string Id, string Name, string Path, string Arguments = "", string WorkingDirectory = "");

/// <summary>
/// What the user changed about the app list. The manager writes it and asks for a refresh.
/// </summary>
/// <param name="Quit">Apps where the user changed whether closing also quits them; see <see cref="QuitRules"/>.</param>
/// <param name="Category">Apps where the user chose a category instead of the guess; see <see cref="AppCategories"/>.</param>
public sealed record Customizations(List<string> Hidden, List<CustomApp> Custom, Dictionary<string, string> ProcessNames,
    Dictionary<string, bool>? Quit = null, Dictionary<string, string>? Category = null)
{
    public const string FileName = "custom.json";

    public static Customizations Empty => new([], [], []);

    public static Customizations Load(string dir)
    {
        try { return DataDir.Load(Path.Combine(dir, FileName), Json.Default.Customizations) ?? Empty; }
        catch (System.Text.Json.JsonException) { return Empty; }
    }

    public void Save(string dir)
    {
        Directory.CreateDirectory(dir);
        DataDir.Save(Path.Combine(dir, FileName), this, Json.Default.Customizations);
    }

    /// <summary>A message for the user, or null when the entry can be added.</summary>
    public static string? Check(string name, string path)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Give it a name.";
        if (string.IsNullOrWhiteSpace(path)) return "Choose what it should open.";
        if (File.Exists(path) || Directory.Exists(path)) return null;
        // Anything else must be an address such as https: or steam:, not a mistyped path.
        return Uri.TryCreate(path, UriKind.Absolute, out var uri) && !uri.IsFile && uri.Scheme.Length > 1
            ? null
            : "That file or folder does not exist, and it is not a web or app address.";
    }
}

public static class CategoryRules
{
    /// <summary>The user's choice if there is a valid one, else the guess.</summary>
    public static string For(Customizations user, string id, string name, string target, string parsingName, string folder = "") =>
        user.Category != null && user.Category.TryGetValue(id, out var chosen) && AppCategories.IsKnown(chosen)
            ? chosen
            : AppCategories.Classify(name, target, parsingName, folder);
}

/// <summary>Closing a window leaves some apps running in the tray. For these, close also ends the program.</summary>
public static class QuitRules
{
    /// <summary>Only a program of its own can be quit: not Store apps, addresses or folders, and never the desktop.</summary>
    public static bool CanQuit(string target) => target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
        && !Path.GetFileName(target).Equals("explorer.exe", StringComparison.OrdinalIgnoreCase);

    public static bool ByDefault(string parsingName, string target) =>
        Path.GetFileName(target).ToLowerInvariant() is "discord.exe" or "steam.exe"
        || parsingName.Equals("com.squirrel.Discord.Discord", StringComparison.OrdinalIgnoreCase);

    public static bool Applies(Customizations user, string id, string parsingName, string target) =>
        CanQuit(target) && (user.Quit != null && user.Quit.TryGetValue(id, out var chosen) ? chosen : ByDefault(parsingName, target));
}
