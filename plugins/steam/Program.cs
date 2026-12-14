using System.Text.Json.Nodes;
using QuickStarts.Sdk;
using QuickStarts.Steam;

ISteam steam = Environment.GetEnvironmentVariable("QS_STEAM_DIR") is { Length: > 0 } folder ? new FakeSteam(folder) : new InstalledSteam();

Plugin.Run((method, parameters) => method switch
{
    "panel.get" => Panel(),
    "panel.action" => Choose(parameters["actionId"]!.GetValue<string>()),
    _ => throw new InvalidOperationException("Unknown request."),
});

List<Account> Saved() => File.Exists(steam.AccountsFile) ? Accounts.Parse(File.ReadAllText(steam.AccountsFile)) : [];

// Who Steam is signed in as; when it is not running, who it would sign in.
Account? Current(List<Account> accounts)
{
    if (!steam.Running) return accounts.Find(a => string.Equals(a.Name, steam.SelectedAccount, StringComparison.OrdinalIgnoreCase));
    var user = steam.LoggedIn;
    return accounts.Find(a => Accounts.ShortId(a.SteamId) == user);
}

bool Asks() => File.Exists(steam.ConfigFile) && Accounts.AsksWhichAccount(File.ReadAllText(steam.ConfigFile));

JsonObject Panel()
{
    var accounts = Saved();
    var current = Current(accounts);
    var items = new JsonArray();
    foreach (var a in accounts)
    {
        var warnings = new List<string>();
        if (steam.Running && a != current) warnings.Add("Steam will close and reopen with this account.");
        if (a != current && Asks()) warnings.Add("Steam's question about which account to use will be turned off.");
        items.Add((JsonNode)new JsonObject
        {
            ["type"] = "choice",
            ["id"] = a.SteamId,
            ["label"] = a.Persona.Length > 0 ? a.Persona : a.Name,
            ["detail"] = a.Remembered ? a.Name : a.Name + " · Steam will ask for the password on the PC",
            ["current"] = a == current,
            ["confirm"] = warnings.Count > 0 ? string.Join(' ', warnings) : null,
        });
    }
    if (accounts.Count == 0) items.Add((JsonNode)new JsonObject { ["type"] = "message", ["text"] = "Steam has no saved accounts on this PC." });
    return new JsonObject
    {
        ["panel"] = new JsonObject { ["title"] = "Choose a Steam account", ["fallback"] = "Update the phone app to choose an account.", ["items"] = items },
    };
}

JsonObject Choose(string steamId)
{
    var accounts = Saved();
    var account = accounts.Find(a => a.SteamId == steamId) ?? throw new InvalidOperationException("That account is no longer saved in Steam.");
    if (steam.Running && account == Current(accounts)) return Outcome(launch: true);   // already signed in: just show it

    // Anything else needs Steam closed: it rewrites these files when it exits.
    if (steam.GameRunning) return Outcome(launch: false, "A game is running. Close it before changing account.");
    if (steam.Running && !steam.Shutdown()) return Outcome(launch: false, "Steam did not close. Close it on the PC and try again.");

    Change(steam.AccountsFile, file => Accounts.Select(file, account.SteamId));
    steam.Select(account.Name);
    // While Steam asks which account to use, it ignores the selection.
    if (Asks()) Change(steam.ConfigFile, Accounts.StopAsking);
    return Outcome(launch: true, account.Remembered ? null : "Enter the password in Steam on the PC.");
}

// Rewrites one of Steam's files, keeping a copy of how it was.
static void Change(string path, Func<string, string> change)
{
    var before = File.ReadAllText(path);
    var after = change(before);
    if (after == before) return;
    File.Copy(path, path + ".quickstarts-backup", overwrite: true);
    File.WriteAllText(path, after);
}

static JsonObject Outcome(bool launch, string? message = null) => new() { ["launch"] = launch, ["message"] = message };
