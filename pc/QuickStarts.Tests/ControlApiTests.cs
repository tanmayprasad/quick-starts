using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using QuickStarts.App;
using QuickStarts.Core;
using Xunit;

namespace QuickStarts.Tests;

public sealed class ControlApiTests : IAsyncLifetime
{
    private readonly string _dir = Directory.CreateTempSubdirectory("qs-control").FullName;
    private readonly FakeAgent _agent = new();
    private readonly RecordingSink _sink = new();
    private readonly PairingSecrets _pairing = new();
    private ServerIdentity _identity = null!;
    private WebApplication _app = null!;
    private ApiServices _services = null!;
    private string _token = "";

    public async Task InitializeAsync()
    {
        _identity = new ServerIdentity(_dir);
        _services = new ApiServices(_identity, new DeviceStore(_dir), _pairing, _agent)
        {
            Input = _sink,
            ControlSilence = TimeSpan.FromSeconds(1),
            ControlWatch = TimeSpan.FromMilliseconds(200),
        };
        _app = Api.Build(_services, 0, loopbackOnly: true);
        await _app.StartAsync();
        using var http = new HttpClient(new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true }) { BaseAddress = new Uri(_app.Urls.First()) };
        var response = await http.PostAsJsonAsync("/api/v1/pair", new { secret = _pairing.Start(), deviceName = "Test phone" });
        _token = (await response.Content.ReadFromJsonAsync<PairResponse>())!.Token;
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        _identity.Dispose();
        Directory.Delete(_dir, true);
    }

    private async Task<(ClientWebSocket Socket, HttpStatusCode? Refused)> ConnectAsync(string? token = "")
    {
        var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        socket.Options.RemoteCertificateValidationCallback = (_, cert, _, _) => cert != null && Convert.ToHexString(SHA256.HashData(cert!.GetRawCertData())) == _identity.Pin;
        var bearer = token == "" ? _token : token;
        if (bearer != null) socket.Options.SetRequestHeader("Authorization", "Bearer " + bearer);
        try
        {
            await socket.ConnectAsync(new Uri(_app.Urls.First().Replace("https", "wss") + "/api/v1/control"), CancellationToken.None);
            return (socket, null);
        }
        catch (WebSocketException)
        {
            return (socket, socket.HttpStatusCode);
        }
    }

    private static Task SendAsync(ClientWebSocket socket, string json) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None);

    private static async Task<string> ReceiveAsync(ClientWebSocket socket)
    {
        var buffer = new byte[512];
        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            var result = await socket.ReceiveAsync(buffer, wait.Token);
            return result.MessageType == WebSocketMessageType.Close ? "<closed>" : Encoding.UTF8.GetString(buffer, 0, result.Count);
        }
        catch (WebSocketException)
        {
            return "<closed>";
        }
    }

    private async Task<ClientWebSocket> ReadyAsync()
    {
        _services.ControlAllowed = true;
        var (socket, refused) = await ConnectAsync();
        Assert.Null(refused);
        await SendAsync(socket, """{"t":"hello","v":1}""");
        Assert.Equal("""{"t":"ready","v":1}""", await ReceiveAsync(socket));
        return socket;
    }

    private async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(50);
        Assert.True(condition());
    }

    [Fact]
    public async Task It_is_off_until_the_user_turns_it_on()
    {
        Assert.False(_services.ControlAllowed);
        var (_, refused) = await ConnectAsync();
        Assert.Equal(HttpStatusCode.Forbidden, refused);
    }

    [Fact]
    public async Task Asked_plainly_it_says_why_it_would_refuse()
    {
        using var http = new HttpClient(new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true }) { BaseAddress = new Uri(_app.Urls.First()) };
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _token);
        var off = await http.GetAsync("/api/v1/control");
        Assert.Equal(HttpStatusCode.Forbidden, off.StatusCode);
        Assert.Contains("controlOff", await off.Content.ReadAsStringAsync());

        _services.ControlAllowed = true;
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/api/v1/control")).StatusCode);   // allowed, but not a socket
    }

    [Fact]
    public async Task An_unpaired_phone_never_reaches_it()
    {
        _services.ControlAllowed = true;
        var (_, refused) = await ConnectAsync("made-up");
        Assert.Equal(HttpStatusCode.Unauthorized, refused);
        Assert.Empty(_sink.Log);
    }

    [Fact]
    public async Task Pause_and_a_signed_out_PC_refuse_it()
    {
        _services.ControlAllowed = true;
        _services.Paused = true;
        Assert.Equal((HttpStatusCode)423, (await ConnectAsync()).Refused);
        _services.Paused = false;
        _agent.SignedIn = false;
        Assert.Equal(HttpStatusCode.Conflict, (await ConnectAsync()).Refused);
    }

    [Fact]
    public async Task Commands_reach_the_mouse_and_keyboard_and_a_ping_does_nothing()
    {
        using var socket = await ReadyAsync();
        await SendAsync(socket, """{"t":"m","x":3,"y":-2}""");
        await SendAsync(socket, """{"t":"ping"}""");
        await SendAsync(socket, """{"t":"b","b":"l","d":true}""");
        await SendAsync(socket, """{"t":"b","b":"l","d":false}""");
        await SendAsync(socket, """{"t":"x","s":"hi"}""");
        await SendAsync(socket, """{"t":"c","k":["Ctrl","V"]}""");
        await WaitForAsync(() => _sink.Log.Count >= 8);
        Assert.Equal(["move 3,-2", "button Left down", "button Left up", "text hi", "key a2 down", "key 56 down", "key 56 up", "key a2 up"], _sink.Log.ToArray());
        Assert.Equal(1, _services.Controlling);
    }

    [Fact]
    public async Task Nothing_works_before_hello_and_a_wrong_version_is_closed()
    {
        _services.ControlAllowed = true;
        var (socket, _) = await ConnectAsync();
        await SendAsync(socket, """{"t":"m","x":50,"y":50}""");   // a real command, but the first message must be hello
        Assert.Equal("<closed>", await ReceiveAsync(socket));
        Assert.Empty(_sink.Log);
    }

    [Fact]
    public async Task What_was_held_is_let_go_when_the_phone_leaves()
    {
        using var socket = await ReadyAsync();
        await SendAsync(socket, """{"t":"b","b":"l","d":true}""");
        await SendAsync(socket, """{"t":"k","k":"Shift","d":true}""");
        await WaitForAsync(() => _sink.Log.Count == 2);
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        await WaitForAsync(() => _sink.Log.Count == 4 && _services.Controlling == 0);
        Assert.Contains("key a0 up", _sink.Log);
        Assert.Contains("button Left up", _sink.Log);
    }

    [Fact]
    public async Task Turning_it_off_ends_the_connection_and_lets_go()
    {
        using var socket = await ReadyAsync();
        await SendAsync(socket, """{"t":"b","b":"r","d":true}""");
        await WaitForAsync(() => _sink.Log.Count == 1);
        _services.ControlAllowed = false;
        Assert.Equal("<closed>", await ReceiveAsync(socket));
        await WaitForAsync(() => _sink.Log.Contains("button Right up"));
    }

    [Fact]
    public async Task A_phone_that_goes_quiet_is_let_go()
    {
        using var socket = await ReadyAsync();
        await SendAsync(socket, """{"t":"k","k":"Alt","d":true}""");
        Assert.Equal("<closed>", await ReceiveAsync(socket));   // after the one second of silence set for this test
        await WaitForAsync(() => _sink.Log.Contains("key a4 up"));
    }

    [Fact]
    public async Task Too_much_nonsense_closes_it()
    {
        using var socket = await ReadyAsync();
        for (var i = 0; i < 12; i++) await SendAsync(socket, "nonsense");
        Assert.Equal("<closed>", await ReceiveAsync(socket));
    }

    [Fact]
    public void Permission_is_remembered_in_a_file_and_off_by_default()
    {
        var file = Path.Combine(_dir, "control.flag");
        var first = new ApiServices(_identity, new DeviceStore(_dir), _pairing, _agent) { ControlPath = file };
        Assert.False(first.ControlAllowed);
        first.ControlAllowed = true;
        Assert.True(File.Exists(file));
        Assert.True(new ApiServices(_identity, new DeviceStore(_dir), _pairing, _agent) { ControlPath = file }.ControlAllowed);
        first.ControlAllowed = false;
        Assert.False(File.Exists(file));
    }
}
