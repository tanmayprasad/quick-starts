namespace QuickStarts.Core.Plugins;

// The contract of docs/plugins.md. Unknown fields are ignored; within a major version changes only add things.

/// <summary>Which apps a plugin extends; one of the three is set.</summary>
public sealed record PluginMatch(string? Scheme = null, string? Program = null, string? AppId = null);

/// <summary><c>manifest.json</c> in the plugin's folder.</summary>
public sealed record PluginManifest(
    string Id, string Name, string Publisher, string Version, int ApiVersion, string Run,
    List<PluginMatch> Matches, List<string>? Args = null, List<string>? Permissions = null, string? MinHostVersion = null);

/// <summary>The app a request is about. Parsing name and target never go to the phone.</summary>
public sealed record PluginApp(string Name, string ParsingName, string Target);

public sealed record PanelItem(
    string Type, string? Id = null, string? Label = null, string? Detail = null, bool Current = false,
    string? Confirm = null, string? Text = null);

/// <summary>What the phone draws. <see cref="Fallback"/> is shown for item types it does not know.</summary>
public sealed record Panel(string Title, List<PanelItem> Items, string? Text = null, string? Fallback = null);

/// <summary>What an action did. With <see cref="Launch"/> the PC then starts the app as usual.</summary>
public sealed record ActionOutcome(bool Launch, string? Message = null);

public sealed record InstalledPlugin(string Id, bool Enabled, Dictionary<string, string> Files);
