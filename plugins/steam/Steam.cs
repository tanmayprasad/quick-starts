using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace QuickStarts.Steam;

/// <summary>The Steam installation: its files, the selected account, and whether it or a game is running.</summary>
public interface ISteam
{
    string AccountsFile { get; }
    string SelectedAccount { get; }
    bool Running { get; }
    bool GameRunning { get; }
    /// <summary>The signed-in account's short number; 0 when nobody is (login or account window).</summary>
    long LoggedIn { get; }
    string ConfigFile { get; }
    void Select(string accountName);
    /// <returns>False when Steam did not close in time.</returns>
    bool Shutdown();
}

public sealed class InstalledSteam : ISteam
{
    private const string Key = @"Software\Valve\Steam";

    private static object? Read(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue(name);
    }

    private static string Folder => (Read("SteamPath") as string)?.Replace('/', '\\')
        ?? throw new InvalidOperationException("Steam is not installed for this user.");

    public string AccountsFile => Path.Combine(Folder, "config", "loginusers.vdf");
    public string SelectedAccount => Read("AutoLoginUser") as string ?? "";
    public bool Running => Process.GetProcessesByName("steam").Length > 0;
    public bool GameRunning => Read("RunningAppID") is int id && id != 0;
    public string ConfigFile => Path.Combine(Folder, "config", "config.vdf");

    public long LoggedIn
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key + @"\ActiveProcess");
            return key?.GetValue("ActiveUser") is int user ? (uint)user : 0;
        }
    }

    public void Select(string accountName)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        key.SetValue("AutoLoginUser", accountName, RegistryValueKind.String);
        key.SetValue("RememberPassword", 1, RegistryValueKind.DWord);
    }

    public bool Shutdown()
    {
        Process.Start(new ProcessStartInfo(Path.Combine(Folder, "steam.exe"), "-shutdown") { UseShellExecute = true })?.Dispose();
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < TimeSpan.FromSeconds(40))
        {
            Thread.Sleep(500);
            if (!Running) return true;
        }
        return false;
    }
}

/// <summary>A made-up installation in a folder (QS_STEAM_DIR), so the plugin can be tested without touching Steam.</summary>
public sealed class FakeSteam(string folder) : ISteam
{
    private string StatePath => Path.Combine(folder, "state.json");
    private JsonObject State => JsonNode.Parse(File.ReadAllText(StatePath))!.AsObject();

    private void Set(string key, JsonNode value)
    {
        var state = State;
        state[key] = value;
        File.WriteAllText(StatePath, state.ToJsonString());
    }

    public string AccountsFile => Path.Combine(folder, "config", "loginusers.vdf");
    public string SelectedAccount => State["selected"]!.GetValue<string>();
    public bool Running => State["running"]!.GetValue<bool>();
    public bool GameRunning => State["game"]!.GetValue<bool>();
    public long LoggedIn => State["user"]?.GetValue<long>() ?? 0;
    public string ConfigFile => Path.Combine(folder, "config", "config.vdf");
    public void Select(string accountName) => Set("selected", accountName);
    public bool Shutdown()
    {
        Set("running", false);
        return true;
    }
}
