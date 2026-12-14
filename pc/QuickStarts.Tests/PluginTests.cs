using System.IO.Compression;
using System.Text.Json;
using QuickStarts.Core;
using QuickStarts.Core.Plugins;

namespace QuickStarts.Tests;

public sealed class PluginTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("qs-plugin").FullName;
    private PluginStore Store => new(Path.Combine(_dir, "data"));
    private static readonly PluginApp Steam = new("Steam", "Valve.Steam", @"C:\x\steam.exe");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("QS_STEAM_DIR", null);
        Directory.Delete(_dir, true);
    }

    private string Package(object manifest, params (string Name, string Text)[] files)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".qsplugin");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open()))
            writer.Write(JsonSerializer.Serialize(manifest, JsonSerializerOptions.Web));
        foreach (var (name, text) in files)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(text);
        }
        return path;
    }

    private static PluginManifest Manifest(string run = "p.cmd", string id = "test.plugin", int api = 1) =>
        new(id, "Test", "Someone", "1.0", api, run, [new PluginMatch(Program: "steam.exe")]);

    [Theory]
    [InlineData("..\\evil", 1, "p.cmd")]
    [InlineData("Bad Id", 1, "p.cmd")]
    [InlineData("ok.id", 2, "p.cmd")]
    [InlineData("ok.id", 1, "..\\..\\windows\\system32\\cmd.exe")]
    [InlineData("ok.id", 1, "missing.exe")]
    public void Bad_packages_are_refused(string id, int api, string run)
    {
        Assert.NotNull(Store.Install(Package(Manifest(run, id, api), ("p.cmd", "@echo off"))));
        Assert.Empty(Store.List());
    }

    [Fact]
    public void A_package_cannot_write_outside_its_folder()
    {
        Assert.NotNull(Store.Install(Package(Manifest(), ("p.cmd", "@echo off"), ("../../escaped.txt", "x"))));
        Assert.False(File.Exists(Path.Combine(_dir, "data", "escaped.txt")));
        Assert.False(File.Exists(Path.Combine(_dir, "escaped.txt")));
    }

    [Fact]
    public void A_changed_plugin_is_not_run()
    {
        Assert.Null(Store.Install(Package(Manifest(), ("p.cmd", "@echo off"))));
        Assert.Single(new PluginHost(Store).Active());
        File.AppendAllText(Path.Combine(Store.List()[0].Folder, "p.cmd"), "\r\nrem changed");
        Assert.False(Store.List()[0].Intact);
        Assert.Empty(new PluginHost(Store).Active());
    }

    [Fact]
    public async Task A_plugin_that_answers_nonsense_is_reported()
    {
        Assert.Null(Store.Install(Package(Manifest(), ("p.cmd", "@echo off\r\necho not json"))));
        await Assert.ThrowsAsync<PluginException>(() => new PluginHost(Store).PanelAsync("a", Steam, 1));
    }

    [Theory]
    [InlineData("steam://rungameid/10", "", true)]
    [InlineData("Valve.Steam", "C:\\x\\Steam.exe", true)]
    [InlineData("Some.App", "C:\\x\\other.exe", false)]
    public void Apps_are_matched(string parsingName, string target, bool expected)
    {
        var manifest = Manifest() with { Matches = [new PluginMatch(Program: "steam.exe"), new PluginMatch(Scheme: "steam")] };
        Assert.Equal(expected, PluginHost.Matches(manifest, new PluginApp("x", parsingName, target)));
    }

    /// <summary>The real Steam plugin, run by the real host, against a made-up Steam folder.</summary>
    [Fact]
    public async Task Steam_plugin_switches_between_saved_accounts()
    {
        var steam = Path.Combine(_dir, "steam");
        Directory.CreateDirectory(Path.Combine(steam, "config"));
        const string accounts = "\"users\"\n{\n" +
            "\t\"76561190000000001\"\n\t{\n\t\t\"AccountName\"\t\t\"first\"\n\t\t\"PersonaName\"\t\t\"First\"\n\t\t\"RememberPassword\"\t\t\"1\"\n\t\t\"AutoLogin\"\t\t\"1\"\n\t}\n" +
            "\t\"76561190000000002\"\n\t{\n\t\t\"AccountName\"\t\t\"second\"\n\t\t\"PersonaName\"\t\t\"Second\"\n\t\t\"RememberPassword\"\t\t\"1\"\n\t\t\"AutoLogin\"\t\t\"0\"\n\t}\n}\n";
        var file = Path.Combine(steam, "config", "loginusers.vdf");
        File.WriteAllText(file, accounts);
        var state = Path.Combine(steam, "state.json");
        const long first = 76561190000000001 - 76561197960265728, second = 76561190000000002 - 76561197960265728;
        const string config = "\"Software\"\n{\n\t\"Language\"\t\t\"english\"\n\t\"AlwaysShowUserChooser\"\t\t\"1\"\n}\n";
        var configFile = Path.Combine(steam, "config", "config.vdf");
        File.WriteAllText(configFile, config);
        File.WriteAllText(state, $$"""{"selected":"first","running":true,"game":false,"user":{{first}}}""");
        Environment.SetEnvironmentVariable("QS_STEAM_DIR", steam);

        // The plugin is built beside the tests.
        var package = Path.Combine(_dir, "steam.qsplugin");
        var built = Path.Combine(_dir, "built");
        var source = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(source.FullName, "plugins", "steam", "manifest.json"))) source = source.Parent!;
        Directory.CreateDirectory(built);
        foreach (var f in Directory.GetFiles(AppContext.BaseDirectory, "SteamPlugin.*")) File.Copy(f, Path.Combine(built, Path.GetFileName(f)));
        File.Copy(Path.Combine(source.FullName, "plugins", "steam", "manifest.json"), Path.Combine(built, "manifest.json"));
        ZipFile.CreateFromDirectory(built, package);
        Assert.Null(Store.Install(package));

        var host = new PluginHost(Store);
        Assert.Null(await host.ActAsync("steam", Steam, "76561190000000002"));   // nothing has been offered yet

        var panel = await host.PanelAsync("steam", Steam, 1);
        Assert.Equal(["First", "Second"], panel!.Items.Select(i => i.Label!));
        Assert.True(panel.Items[0].Current);
        Assert.NotNull(panel.Items[1].Confirm);
        Assert.Null(await host.ActAsync("steam", Steam, "something-else"));

        var same = await host.ActAsync("steam", Steam, "76561190000000001");
        Assert.True(same!.Launch);
        Assert.Contains("\"running\":true", File.ReadAllText(state));

        Assert.Equal(config, File.ReadAllText(configFile));   // already signed in: nothing is touched

        var switched = await host.ActAsync("steam", Steam, "76561190000000002");
        Assert.True(switched!.Launch);
        var after = File.ReadAllText(state);
        Assert.Contains("\"selected\":\"second\"", after);
        Assert.Contains("\"running\":false", after);
        Assert.Equal(accounts, File.ReadAllText(file + ".quickstarts-backup"));
        Assert.Equal(accounts.Replace("\"AutoLogin\"\t\t\"1\"", "\"AutoLogin\"\t\t\"X\"").Replace("\"AutoLogin\"\t\t\"0\"", "\"AutoLogin\"\t\t\"1\"").Replace("\"X\"", "\"0\""),
            File.ReadAllText(file));

        Assert.Equal(config.Replace("\"AlwaysShowUserChooser\"\t\t\"1\"", "\"AlwaysShowUserChooser\"\t\t\"0\""), File.ReadAllText(configFile));
        Assert.Equal(config, File.ReadAllText(configFile + ".quickstarts-backup"));

        // Steam waiting on its account window (nobody signed in) is restarted even for the selected account.
        File.WriteAllText(state, """{"selected":"second","running":true,"game":false,"user":0}""");
        await host.PanelAsync("steam", Steam, 1);
        Assert.True((await host.ActAsync("steam", Steam, "76561190000000002"))!.Launch);
        Assert.Contains("\"running\":false", File.ReadAllText(state));

        File.WriteAllText(state, $$"""{"selected":"second","running":true,"game":true,"user":{{second}}}""");
        await host.PanelAsync("steam", Steam, 1);
        var refused = await host.ActAsync("steam", Steam, "76561190000000001");
        Assert.False(refused!.Launch);
        Assert.Contains("game is running", refused.Message);
    }
}
