using System.Diagnostics;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Makaretu.Dns;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Spike;

// Sprint 0 spike: app scan + icons, TLS with a pinned self-signed certificate, and mDNS. Prints counts, not app lists.
var iconDir = args.Length > 0 ? args[0] : null;

var clock = Stopwatch.StartNew();
var idle = args.Contains("--idle");
var apps = idle ? [] : Shell.Apps();
Console.WriteLine($"SCAN  {apps.Count} apps in {clock.ElapsedMilliseconds} ms");

clock.Restart();
int ok = 0, bytes = 0;
foreach (var app in apps)
{
    if (Icons.Png(app.Item, 96) is not { } png) continue;
    ok++;
    bytes += png.Length;
    if (iconDir != null && app.Name is "Notepad" or "Calculator" or "Paint")
        File.WriteAllBytes(Path.Combine(iconDir, app.Name + ".png"), png);
}
Console.WriteLine($"ICONS {ok}/{apps.Count} in {clock.ElapsedMilliseconds} ms, {bytes / 1024} KB total");

using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
var request = new CertificateRequest("CN=Quick Starts", key, HashAlgorithmName.SHA256);
using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(5));
// Windows TLS cannot use an in-memory key, so round-trip through PKCS#12.
using var cert = X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pkcs12), null);
var pin = Convert.ToHexString(SHA256.HashData(cert.RawData));

var builder = WebApplication.CreateSlimBuilder();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.WebHost.UseKestrelHttpsConfiguration();
builder.WebHost.ConfigureKestrel(k => k.ListenLocalhost(8770, l => l.UseHttps(cert)));
var web = builder.Build();
web.MapGet("/ping", () => "pong");
await web.StartAsync();

using var handler = new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = (_, c, _, _) => c != null && Convert.ToHexString(SHA256.HashData(c.RawData)) == pin,
};
using var client = new HttpClient(handler);
Console.WriteLine($"TLS   pinned request -> {await client.GetStringAsync("https://localhost:8770/ping")}");

using var responder = new ServiceDiscovery();
var profile = new ServiceProfile("Quick Starts spike", "_quickstarts._tcp", 8770);
responder.Advertise(profile);
using var finder = new ServiceDiscovery();
var found = new TaskCompletionSource<bool>();
finder.ServiceInstanceDiscovered += (_, e) =>
{
    if (e.ServiceInstanceName.ToString().Contains("_quickstarts", StringComparison.Ordinal)) found.TrySetResult(true);
};
finder.QueryServiceInstances("_quickstarts._tcp");
var seen = await Task.WhenAny(found.Task, Task.Delay(4000)) == found.Task;
Console.WriteLine($"MDNS  {(seen ? "advertised service discovered" : "NOT discovered")}");

GC.Collect();
using var me = Process.GetCurrentProcess();
me.Refresh();
Console.WriteLine($"MEM   private {me.PrivateMemorySize64 / 1048576} MB, working set {me.WorkingSet64 / 1048576} MB");
if (idle) await Task.Delay(TimeSpan.FromSeconds(30));
await web.StopAsync();
