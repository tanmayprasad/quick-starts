using System.Text.RegularExpressions;

namespace QuickStarts.Steam;

public sealed record Account(string SteamId, string Name, string Persona, bool Remembered);

/// <summary>
/// Steam's saved-accounts file (config/loginusers.vdf). Only the values that choose the account are changed, so the
/// rest of the file is kept exactly. It holds no passwords, and none are read.
/// </summary>
public static partial class Accounts
{
    [GeneratedRegex("\"(?<id>\\d{17})\"\\s*\\{(?<body>[^{}]*)\\}")]
    private static partial Regex Block();

    private static string Value(string body, string key) =>
        Regex.Match(body, $"\"{key}\"\\s+\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase) is { Success: true } m
            ? m.Groups["v"].Value.Replace("\\\"", "\"").Replace("\\\\", "\\")
            : "";

    public static List<Account> Parse(string file) => Block().Matches(file)
        .Select(m => (Id: m.Groups["id"].Value, Body: m.Groups["body"].Value))
        .Select(b => new Account(b.Id, Value(b.Body, "AccountName"), Value(b.Body, "PersonaName"), Value(b.Body, "RememberPassword") == "1"))
        .Where(a => a.Name.Length > 0)
        .ToList();

    private const string Chooser = "(\"AlwaysShowUserChooser\"\\s+\")([01])(\")";

    /// <summary>Steam's "ask which account to use" setting, in config/config.vdf. While it is on, Steam signs in nobody by itself.</summary>
    public static bool AsksWhichAccount(string config) => Regex.Match(config, Chooser) is { Success: true } m && m.Groups[2].Value == "1";

    public static string StopAsking(string config) => Regex.Replace(config, Chooser, "${1}0${3}");

    /// <summary>The number Steam uses for a signed-in account, from the long one in its files.</summary>
    public static long ShortId(string steamId) => long.TryParse(steamId, out var id) ? id - 76561197960265728L : 0;

    /// <summary>Marks one account as the one Steam should sign in with.</summary>
    public static string Select(string file, string steamId) => Block().Replace(file, m =>
    {
        var chosen = m.Groups["id"].Value == steamId ? "1" : "0";
        // Whichever of the flags this version of Steam uses; keys it does not have are not added.
        var body = Regex.Replace(m.Groups["body"].Value, "(\"(?:AutoLogin|MostRecent|AllowAutoLogin)\"\\s+\")[01](\")",
            "${1}" + chosen + "${2}", RegexOptions.IgnoreCase);
        return m.Value.Replace(m.Groups["body"].Value, body);
    });
}
