namespace QuickStarts.Core;

/// <summary>One scanned app. Parsing name and target never leave the PC. <paramref name="Created"/> is when the app's shortcut or program was created, in Unix seconds (0 when unknown); it only orders the list on the PC.</summary>
public sealed record ScanEntry(string Id, string Name, string Kind, string IconHash, string ParsingName, string Target, string Folder = "", long Created = 0);

/// <summary>What the scan helper found, and what the Start menu and packages looked like at the time.</summary>
public sealed record ScanResult(string Stamp, List<ScanEntry> Apps)
{
    public const string FileName = "scan.json";
    public const string IconFolder = "icons-v3";   // bump when icons are drawn differently

    public static ScanResult? Load(string dir)
    {
        try { return DataDir.Load(Path.Combine(dir, FileName), Json.Default.ScanResult); }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException) { return null; }
    }

    public void Save(string dir) => DataDir.Save(Path.Combine(dir, FileName), this, Json.Default.ScanResult);
}
