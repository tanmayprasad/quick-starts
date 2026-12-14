namespace QuickStarts.Core;

/// <summary>An app the user added on the PC. The phone only ever learns its id and name.</summary>
public sealed record CustomApp(string Id, string Name, string Path, string Arguments = "", string WorkingDirectory = "");

/// <summary>
/// What the user changed about the app list. The manager writes it and asks for a refresh.
/// </summary>
public sealed record Customizations(List<string> Hidden, List<CustomApp> Custom, Dictionary<string, string> ProcessNames)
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
