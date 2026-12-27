using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using QuickStarts.Core;
using QuickStarts.App;

namespace QuickStarts.Tests;

internal sealed class FakeAgent : IAgent
{
    public bool SignedIn { get; set; } = true;
    public List<IpcRequest> Requests { get; } = [];
    public Task<IpcReply?> SendAsync(IpcRequest request, CancellationToken ct = default) => Task.FromResult<IpcReply?>(
        !SignedIn ? null : Record(request).Cmd switch
        {
            "apps" => new IpcReply(true, Apps: [new AppInfo("a1", "Atlas Browser", "desktop", "h1", Category: "browsers")]),
            "start" => request.Arg == "a1" ? new IpcReply(true, Data: "started") : new IpcReply(false),
            "close" => new IpcReply(true, Data: request.Flag ? "closed" : "stillOpen"),
            "running" => new IpcReply(true, Ids: ["a1"], Data: "r1"),
            "activity" => new IpcReply(true, Ids: ["a1"], Background: ["a2"], Data: "r1"),
            "power" => new IpcReply(true),
            "groups" => new IpcReply(true, Groups: [new GroupInfo("g1", "Work", ["a1"])]),
            "shortcuts" => new IpcReply(true, Shortcuts: [new ShortcutDef("Paste", ["Ctrl", "V"]), new ShortcutDef("Notepad", ["Win", "R"], true, [new(["Win", "R"]), new(null, "notepad"), new(["Enter"])])]),
            "layout" => new IpcReply(true, Layout: ControlLayoutStore.Default()),
            "group" => request.Arg == "g1" ? new IpcReply(true, Results: [new GroupResult("a1", "Atlas Browser", request.Flag ? "closed" : "started")])
                : request.Arg == "busy" ? new IpcReply(false, Message: "busy") : new IpcReply(false),
            "pin" => new IpcReply(request.Arg == "a1"),
            "panel" => request.Arg == "a1"
                ? new IpcReply(true, Panel: new QuickStarts.Core.Plugins.Panel("Choose", [new QuickStarts.Core.Plugins.PanelItem("choice", "x", "X")]))
                : new IpcReply(false),
            "action" => request.Arg2 == "x" ? new IpcReply(true, Data: "started", Message: "Hello") : new IpcReply(false),
            "icon" => request.Arg == "a1" ? new IpcReply(true, Bytes: [1, 2, 3]) : new IpcReply(false),
            _ => new IpcReply(true),
        });

    private IpcRequest Record(IpcRequest request)
    {
        Requests.Add(request);
        return request;
    }
}

public sealed class ApiTests : IAsyncLifetime
{
    private readonly string _dir = Directory.CreateTempSubdirectory("qs-test").FullName;
    private readonly FakeAgent _agent = new();
    private readonly PairingSecrets _pairing = new();
    private ServerIdentity _identity = null!;
    private DeviceStore _devices = null!;
    private WebApplication _app = null!;
    private ApiServices _services = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _identity = new ServerIdentity(_dir);
        _devices = new DeviceStore(_dir);
        _services = new ApiServices(_identity, _devices, _pairing, _agent);
        _app = Api.Build(_services, 0, loopbackOnly: true);
        await _app.StartAsync();
        _client = new HttpClient(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, cert, _, _) =>
                cert != null && Convert.ToHexString(SHA256.HashData(cert.RawData)) == _identity.Pin,
        }) { BaseAddress = new Uri(_app.Urls.First()) };
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        _identity.Dispose();
        Directory.Delete(_dir, true);
    }

    private async Task<PairResponse> PairAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/pair", new { secret = _pairing.Start(), deviceName = "Test phone" });
        response.EnsureSuccessStatusCode();
        var paired = (await response.Content.ReadFromJsonAsync<PairResponse>())!;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", paired.Token);
        return paired;
    }

    [Theory]
    [InlineData("/api/v1/status")]
    [InlineData("/api/v1/running")]
    [InlineData("/api/v1/activity")]
    [InlineData("/api/v1/groups")]
    [InlineData("/api/v1/apps")]
    [InlineData("/api/v1/apps/a1/icon")]
    public async Task Unpaired_phone_is_refused(string path)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(path)).StatusCode);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "made-up");
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task A_paired_phone_gets_the_control_layout_and_an_unpaired_one_does_not()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/layout")).StatusCode);
        await PairAsync();
        var layout = await _client.GetFromJsonAsync<ControlLayout>("/api/v1/layout");
        Assert.Equal(6, layout!.Columns);
        Assert.Equal(16, layout.Rows);
        Assert.Contains(layout.Panels, p => p.Id == "pad");
        Assert.Contains("\"panels\":[{\"id\":\"pad\"", await _client.GetStringAsync("/api/v1/layout"));
    }

    [Fact]
    public async Task A_paired_phone_gets_the_shortcuts_and_an_unpaired_one_does_not()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/shortcuts")).StatusCode);
        await PairAsync();
        var list = await _client.GetFromJsonAsync<List<ShortcutDef>>("/api/v1/shortcuts");
        Assert.Equal(2, list!.Count);
        var paste = list[0];
        Assert.Equal("Paste", paste.Label);
        Assert.Equal(["Ctrl", "V"], paste.Keys);
        Assert.Equal("notepad", list[1].Steps![1].Text);
        Assert.Equal(["Win", "R"], list[1].Keys);
        Assert.Contains("\"label\":\"Paste\"", await _client.GetStringAsync("/api/v1/shortcuts"));
    }

    [Fact]
    public async Task Paired_phone_lists_apps_and_icons()
    {
        await PairAsync();
        var apps = await _client.GetFromJsonAsync<List<AppInfo>>("/api/v1/apps");
        Assert.Equal("Atlas Browser", Assert.Single(apps!).Name);
        Assert.Equal("browsers", apps![0].Category);
        Assert.Contains("\"category\":\"browsers\"", await _client.GetStringAsync("/api/v1/apps"));
        Assert.Equal(new byte[] { 1, 2, 3 }, await _client.GetByteArrayAsync("/api/v1/apps/a1/icon"));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/v1/apps/zz/icon")).StatusCode);
        Assert.Equal("active", (await _client.GetFromJsonAsync<StatusResponse>("/api/v1/status"))!.Session);
        Assert.Equal(["a1"], await _client.GetFromJsonAsync<List<string>>("/api/v1/running"));
        var activity = await _client.GetFromJsonAsync<ActivityInfo>("/api/v1/activity");
        Assert.Equal(["a1"], activity!.Running);
        Assert.Equal(["a2"], activity.Background);
    }

    [Fact]
    public async Task Start_close_and_pin_pass_the_id_and_the_force_flag()
    {
        await PairAsync();
        var start = await _client.PostAsync("/api/v1/apps/a1/start", null);
        Assert.Equal("started", (await start.Content.ReadFromJsonAsync<ActionResult>())!.Result);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/api/v1/apps/zz/start", null)).StatusCode);

        var polite = await _client.PostAsJsonAsync("/api/v1/apps/a1/close", new { force = false });
        Assert.Equal("stillOpen", (await polite.Content.ReadFromJsonAsync<ActionResult>())!.Result);
        var forced = await _client.PostAsJsonAsync("/api/v1/apps/a1/close", new { force = true });
        Assert.Equal("closed", (await forced.Content.ReadFromJsonAsync<ActionResult>())!.Result);

        Assert.True((await _client.PutAsJsonAsync("/api/v1/apps/a1/pin", new { pinned = true })).IsSuccessStatusCode);
        Assert.Contains(new IpcRequest("pin", "a1", true), _agent.Requests);
    }

    [Theory]
    [InlineData("POST", "/api/v1/apps/a1/start")]
    [InlineData("POST", "/api/v1/apps/a1/close")]
    [InlineData("PUT", "/api/v1/apps/a1/pin")]
    [InlineData("POST", "/api/v1/groups/g1/start")]
    [InlineData("POST", "/api/v1/power")]
    [InlineData("POST", "/api/v1/groups/g1/close")]
    public async Task Actions_need_pairing(string method, string path)
    {
        var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path) { Content = JsonContent.Create(new { force = true }) });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_agent.Requests);
    }

    [Fact]
    public async Task Groups_are_listed_started_and_closed()
    {
        await PairAsync();
        Assert.Equal("Work", Assert.Single((await _client.GetFromJsonAsync<List<GroupInfo>>("/api/v1/groups"))!).Name);
        var start = await _client.PostAsync("/api/v1/groups/g1/start", null);
        Assert.Equal("started", Assert.Single((await start.Content.ReadFromJsonAsync<List<GroupResult>>())!).Result);
        var close = await _client.PostAsync("/api/v1/groups/g1/close", null);
        Assert.Equal("closed", Assert.Single((await close.Content.ReadFromJsonAsync<List<GroupResult>>())!).Result);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.PostAsync("/api/v1/groups/busy/start", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/api/v1/groups/zz/start", null)).StatusCode);
    }

    [Fact]
    public async Task Only_known_power_actions_are_passed_on()
    {
        await PairAsync();
        Assert.True((await _client.PostAsJsonAsync("/api/v1/power", new { action = "lock" })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/v1/power", new { action = "sleep" })).StatusCode);
        Assert.Equal([new IpcRequest("power", "lock")], _agent.Requests);
    }

    [Fact]
    public async Task Open_apps_come_with_the_revision_of_the_PCs_lists()
    {
        await PairAsync();
        Assert.Equal("r1", (await _client.GetAsync("/api/v1/running")).Headers.GetValues("X-Revision").Single());
    }

    [Fact]
    public void A_pause_survives_a_restart()
    {
        var file = Path.Combine(Path.GetTempPath(), "qs-pause-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = new ApiServices(_services.Identity, _services.Devices, _services.Pairing, _services.Agent) { PausePath = file };
            Assert.False(first.Paused);
            first.Paused = true;
            Assert.True(new ApiServices(_services.Identity, _services.Devices, _services.Pairing, _services.Agent) { PausePath = file }.Paused);
            first.Paused = false;
            Assert.False(new ApiServices(_services.Identity, _services.Devices, _services.Pairing, _services.Agent) { PausePath = file }.Paused);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public async Task Paused_PC_refuses_paired_phones()
    {
        await PairAsync();
        _services.Paused = true;
        Assert.Equal((HttpStatusCode)423, (await _client.PostAsync("/api/v1/apps/a1/start", null)).StatusCode);
        Assert.Empty(_agent.Requests);
        _services.Paused = false;
        Assert.True((await _client.GetAsync("/api/v1/apps")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Panel_and_actions_reach_the_plugin_host_only_for_paired_phones()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/apps/a1/panel")).StatusCode);
        Assert.Empty(_agent.Requests);
        await PairAsync();

        var panel = await _client.GetStringAsync("/api/v1/apps/a1/panel?ui=1");
        Assert.Contains("\"title\":\"Choose\"", panel);
        Assert.Contains(new IpcRequest("panel", "a1", Number: 1), _agent.Requests);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/v1/apps/zz/panel")).StatusCode);

        var done = await _client.PostAsync("/api/v1/apps/a1/panel/actions/x", null);
        var result = (await done.Content.ReadFromJsonAsync<ActionResult>())!;
        Assert.Equal(("started", "Hello"), (result.Result, result.Message));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/api/v1/apps/a1/panel/actions/other", null)).StatusCode);
    }

    [Fact]
    public async Task Removed_phone_is_refused()
    {
        var paired = await PairAsync();
        Assert.True(_devices.Remove(paired.DeviceId));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/apps")).StatusCode);
    }

    [Fact]
    public async Task A_pairing_code_works_once()
    {
        var secret = _pairing.Start();
        var body = new { secret, deviceName = "a" };
        Assert.True((await _client.PostAsJsonAsync("/api/v1/pair", body)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.PostAsJsonAsync("/api/v1/pair", body)).StatusCode);
    }

    [Fact]
    public async Task Repeated_bad_tokens_lock_the_client_out()
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "guess");
        for (var i = 0; i < 10; i++) await _client.GetAsync("/api/v1/apps");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await _client.GetAsync("/api/v1/apps")).StatusCode);
    }

    [Fact]
    public async Task Nobody_signed_in_is_reported()
    {
        await PairAsync();
        _agent.SignedIn = false;
        Assert.Equal(HttpStatusCode.Conflict, (await _client.GetAsync("/api/v1/apps")).StatusCode);
        Assert.Equal("signedOut", (await _client.GetFromJsonAsync<StatusResponse>("/api/v1/status"))!.Session);
    }

    [Fact]
    public void Paired_phones_and_certificate_survive_a_restart()
    {
        var (_, token) = _devices.Add("Phone");
        Assert.NotNull(new DeviceStore(_dir).Find(token));
        using var again = new ServerIdentity(_dir);
        Assert.Equal(_identity.Pin, again.Pin);
        Assert.DoesNotContain(token, File.ReadAllText(Path.Combine(_dir, "devices.json")));
    }
}

public sealed class CoreTests
{
    [Fact]
    public void Pairing_code_expires()
    {
        var now = DateTimeOffset.UtcNow;
        var pairing = new PairingSecrets(() => now);
        var secret = pairing.Start();
        now += PairingSecrets.Lifetime + TimeSpan.FromSeconds(1);
        Assert.False(pairing.TryUse(secret));
    }

    [Theory]
    [InlineData("Atlas Browser", "Atlas.Browser", true)]
    [InlineData("Get Help", "Vendor.GetHelp_abc!App", true)]
    [InlineData("Uninstall Atlas", "{x}\\atlas\\unins000.exe", false)]
    [InlineData("Atlas Help", "{x}\\atlas\\help.exe", false)]
    [InlineData("Visit us", "https://example.com/", false)]
    [InlineData("Notes", "{x}\\atlas\\readme.txt", false)]
    public void Only_apps_are_listed(string name, string id, bool expected) => Assert.Equal(expected, AppFilter.IsApp(name, id));

    [Fact]
    public void Game_shortcuts_give_their_icon_file()
    {
        var link = AppFilter.ShortcutIcon(["[InternetShortcut]", "IDList=", "URL=steam://rungameid/10", "IconFile=C:\\games\\a.ico"]);
        Assert.Equal(("steam://rungameid/10", "C:\\games\\a.ico"), link);
        Assert.Null(AppFilter.ShortcutIcon(["URL=steam://rungameid/10"]));
    }

    [Theory]
    [InlineData("Vendor.Calc_x!App", "", "Vendor.Calc_x!App", "", "C:\\host.exe", true)]
    [InlineData("Chrome", "C:\\c\\chrome.exe", "Chrome.App.other", "", "C:\\c\\chrome.exe", false)]
    [InlineData("Vendor.Tool!App", "", "", "vendor.tool!app", "C:\\t.exe", true)]
    [InlineData("{id}\\charmap.exe", "C:\\w\\charmap.exe", "", "", "c:\\W\\CharMap.exe", true)]
    [InlineData("{id}\\charmap.exe", "C:\\w\\charmap.exe", "", "", "C:\\w\\other.exe", false)]
    [InlineData("Some.Id", "", "", "", "", false)]
    [InlineData("Microsoft.Windows.Explorer", "", "", "", "C:\\Windows\\explorer.exe", true)]
    public void Windows_are_matched_to_apps(string name, string target, string windowId, string processId, string exe, bool expected) =>
        Assert.Equal(expected, AppMatcher.Matches(name, target, windowId, processId, exe));

    [Fact]
    public void Custom_apps_are_checked_and_saved()
    {
        var dir = Directory.CreateTempSubdirectory("qs-custom").FullName;
        try
        {
            Assert.Null(Customizations.Check("Site", "https://example.com/"));
            Assert.Null(Customizations.Check("Folder", dir));
            Assert.NotNull(Customizations.Check("", dir));
            Assert.NotNull(Customizations.Check("Missing", "C:\\no\\such\\thing.exe"));
            Assert.NotNull(Customizations.Check("Words", "just words"));

            new Customizations(["h1"], [new CustomApp("c1", "Site", "https://example.com/")], new() { ["a"] = "game" }).Save(dir);
            var loaded = Customizations.Load(dir);
            Assert.Equal("h1", Assert.Single(loaded.Hidden));
            Assert.Equal("Site", Assert.Single(loaded.Custom).Name);
            Assert.Equal("game", loaded.ProcessNames["a"]);

            File.WriteAllText(Path.Combine(dir, Customizations.FileName), "not json");
            Assert.Empty(Customizations.Load(dir).Custom);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_process_name_or_a_custom_program_marks_an_app_open()
    {
        Assert.True(AppMatcher.Matches("Some.Launcher", "", "Other.Id", "", "C:\\g\\game.exe", "game.exe"));
        Assert.True(AppMatcher.Matches("custom:c1", "C:\\t\\tool.exe", "Declared.Id", "", "C:\\t\\tool.exe"));
        Assert.False(AppMatcher.Matches("custom:c1", "C:\\t\\tool.exe", "", "", "C:\\t\\other.exe"));
    }

    [Theory]
    [InlineData("C:\\Steam\\bin\\cef\\steamwebhelper.exe", "", true)]
    [InlineData("C:\\Steam\\bin\\cef\\steamwebhelper.exe", "Valve.Helper.Window", true)]
    [InlineData("C:\\Steam\\steamapps\\common\\Game\\game.exe", "", false)]
    [InlineData("C:\\Elsewhere\\steamwebhelper.exe", "", false)]
    public void Steams_helper_window_counts_as_Steam_and_a_game_does_not(string exe, string windowId, bool expected) =>
        Assert.Equal(expected, AppMatcher.Matches("Valve.Steam", "C:\\Steam\\steam.exe", windowId, "", exe));

    [Fact]
    public void Subnet_check()
    {
        var mask = IPAddress.Parse("255.255.255.0");
        var pc = IPAddress.Parse("192.168.1.10");
        Assert.True(Network.SameSubnet(IPAddress.Parse("192.168.1.77"), pc, mask));
        Assert.False(Network.SameSubnet(IPAddress.Parse("192.168.2.77"), pc, mask));
        Assert.False(Network.IsLocal(IPAddress.Parse("8.8.8.8")));
    }
}
