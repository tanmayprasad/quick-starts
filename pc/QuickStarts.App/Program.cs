using System.Diagnostics;
using System.IO.Pipes;
using Microsoft.AspNetCore.Builder;
using Microsoft.Win32;
using QuickStarts.App;
using QuickStarts.Core;
using QuickStarts.Core.Plugins;

// The whole PC side in one program: tray icon, network service and app control. Runs as the signed-in user.
if (args is ["--scan"])
{
    Scanner.Run(DataDir.Default);
    return;
}

using var single = new Mutex(true, "QuickStarts.Background", out var first);
if (!first) return;

var port = int.TryParse(Environment.GetEnvironmentVariable("QUICKSTARTS_PORT"), out var p) ? p : 8770;
using var identity = new ServerIdentity(DataDir.Default);
var devices = new DeviceStore(DataDir.Default);
var pairing = new PairingSecrets();
var plugins = new PluginHost(new PluginStore(DataDir.Default));
var catalogue = new Catalogue(DataDir.Default, plugins);
var services = new ApiServices(identity, devices, pairing, new LocalAgent(catalogue, new Actions(catalogue), plugins))
{
    PausePath = Path.Combine(DataDir.Default, "paused.flag"),
    ControlPath = Path.Combine(DataDir.Default, "control.flag"),
    Input = new WinInput(),
};
services.ControlChanged = Tray.Refresh;

await using var web = Api.Build(services, port);
await web.StartAsync();
using var discovery = new Discovery(identity.Info.Name, port,
    new Dictionary<string, string> { ["name"] = identity.Info.Name, ["id"] = identity.Info.Id, ["ver"] = "1" });
UpdateStartupEntry();

var exiting = new CancellationTokenSource();
var admin = Task.Run(() => AdminAsync(exiting.Token));
_ = Task.Run(() => catalogue.Refresh());

// Blocks this thread until Exit.
Tray.Run(
    openManager: () =>
    {
        var manager = Path.Combine(AppContext.BaseDirectory, "QuickStarts.Manager.exe");
        if (File.Exists(manager)) Process.Start(new ProcessStartInfo(manager) { UseShellExecute = true })?.Dispose();
    },
    isPaused: () => services.Paused,
    setPaused: value => services.Paused = value,
    isControlAllowed: () => services.ControlAllowed,
    setControlAllowed: value => services.ControlAllowed = value,
    isControlling: () => services.Controlling > 0,
    exit: CloseManager);

await exiting.CancelAsync();
await admin;
await web.StopAsync();

// Exit means the whole of Quick Starts: the manager window, which is a program of its own, goes too.
// Only the one beside this program, and only after asking it politely.
static void CloseManager()
{
    var manager = Path.Combine(AppContext.BaseDirectory, "QuickStarts.Manager.exe");
    foreach (var process in Process.GetProcessesByName("QuickStarts.Manager"))
    {
        try
        {
            if (!string.Equals(process.MainModule?.FileName, manager, StringComparison.OrdinalIgnoreCase)) continue;
            if (!process.CloseMainWindow() || !process.WaitForExit(3000)) process.Kill();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException) { }
        finally { process.Dispose(); }
    }
}

// Earlier builds started two programs at sign-in; keep the user's choice and point it at this one.
static void UpdateStartupEntry()
{
    using var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
    if (run == null) return;
    var old = new[] { "QuickStarts.Service", "QuickStarts.Agent" };
    if (old.All(name => run.GetValue(name) == null)) return;
    run.SetValue("QuickStarts", $"\"{Environment.ProcessPath}\"");
    foreach (var name in old) run.DeleteValue(name, throwOnMissingValue: false);
}

// Requests from the manager window on this PC.
async Task AdminAsync(CancellationToken ct)
{
    while (!ct.IsCancellationRequested)
    {
        try
        {
            await using var pipe = new NamedPipeServerStream(Ipc.AdminPipe, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.WaitForConnectionAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(70));
            var request = await Ipc.ReadAsync(pipe, Json.Default.IpcRequest, timeout.Token);
            var reply = request.Cmd switch
            {
                "startPairing" => new IpcReply(true, Code: new PairingCode(1, identity.Info.Id, identity.Info.Name,
                    Network.Addresses(), port, identity.Pin, pairing.Start(), Network.MacAddresses())),
                "devices" => new IpcReply(true, Devices: devices.List(), Paused: services.Paused),
                "remove" => new IpcReply(devices.Remove(request.Arg ?? "")),
                "pause" => new IpcReply(true, Paused: services.Paused = request.Flag),
                "rescan" => Rescan(request.Flag),
                _ => new IpcReply(false),
            };
            await Ipc.WriteAsync(pipe, reply, Json.Default.IpcReply, timeout.Token);
            pipe.WaitForPipeDrain();
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
        catch (InvalidDataException) { }
    }
}

IpcReply Rescan(bool force)
{
    catalogue.Refresh(force);
    return new IpcReply(true);
}
