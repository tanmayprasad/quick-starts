using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace QuickStarts.Core.Plugins;

/// <summary>The plugin did not answer properly; the message is for the person using the phone.</summary>
public sealed class PluginException(string message) : Exception(message);

/// <summary>
/// Runs a plugin's program for one request and talks JSON-RPC 2.0 to it, one message per line. Nothing stays running,
/// so an installed plugin costs no memory while idle. Time and size are limited.
/// </summary>
public static class PluginRunner
{
    private const int MaxReply = 256 * 1024;

    public static async Task<JsonNode> CallAsync(PluginInfo plugin, string method, JsonObject parameters, TimeSpan timeout)
    {
        var start = new ProcessStartInfo(Path.Combine(plugin.Folder, plugin.Manifest.Run))
        {
            WorkingDirectory = plugin.Folder, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in plugin.Manifest.Args ?? []) start.ArgumentList.Add(argument);

        using var cancel = new CancellationTokenSource(timeout);
        Process? process = null;
        try
        {
            process = Process.Start(start) ?? throw new PluginException($"{plugin.Manifest.Name} could not be started.");
            var hello = await ExchangeAsync(process, 1, "initialize", new JsonObject { ["apiVersion"] = PluginStore.ApiVersion }, cancel.Token);
            if (hello["apiVersion"]?.GetValue<int>() != PluginStore.ApiVersion)
                throw new PluginException($"{plugin.Manifest.Name} speaks a different plugin version.");
            return await ExchangeAsync(process, 2, method, parameters, cancel.Token);
        }
        catch (OperationCanceledException)
        {
            throw new PluginException($"{plugin.Manifest.Name} took too long.");
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or System.ComponentModel.Win32Exception or FormatException)
        {
            throw new PluginException($"{plugin.Manifest.Name} did not answer properly.");
        }
        finally
        {
            if (process != null)
            {
                // Only the plugin itself: anything it started (a launcher, say) is left running.
                try
                {
                    process.StandardInput.Close();
                    if (!process.WaitForExit(1000)) process.Kill();
                }
                catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
                process.Dispose();
            }
        }
    }

    private static async Task<JsonNode> ExchangeAsync(Process process, int id, string method, JsonObject parameters, CancellationToken ct)
    {
        var request = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters };
        await process.StandardInput.WriteLineAsync(request.ToJsonString().AsMemory(), ct);
        await process.StandardInput.FlushAsync(ct);

        var line = new StringBuilder();
        var one = new char[1];
        while (true)
        {
            if (await process.StandardOutput.ReadAsync(one.AsMemory(), ct) == 0) throw new IOException("The plugin closed.");
            if (one[0] == '\n') break;
            if (line.Length >= MaxReply) throw new IOException("The reply is too long.");
            line.Append(one[0]);
        }
        var reply = JsonNode.Parse(line.ToString()) as JsonObject ?? throw new JsonException("Not an object.");
        if (reply["error"] is JsonObject error) throw new PluginException(error["message"]?.GetValue<string>() ?? "The plugin reported an error.");
        return reply["result"] ?? throw new JsonException("No result.");
    }
}

/// <summary>Finds the plugin for an app and passes the phone's requests to it, allowing only what it just offered.</summary>
public sealed class PluginHost(PluginStore store)
{
    private readonly Dictionary<string, HashSet<string>> _offered = [];

    public static bool Matches(PluginManifest manifest, PluginApp app) => manifest.Matches.Any(m =>
        (m.Scheme is { Length: > 0 } s && app.ParsingName.StartsWith(s + "://", StringComparison.OrdinalIgnoreCase)) ||
        (m.Program is { Length: > 0 } p && string.Equals(Path.GetFileName(app.Target), p, StringComparison.OrdinalIgnoreCase)) ||
        (m.AppId is { Length: > 0 } a && string.Equals(app.ParsingName, a, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The enabled, unchanged plugins.</summary>
    public List<PluginInfo> Active() => store.List().Where(p => p.Enabled && p.Intact).ToList();

    private PluginInfo? For(PluginApp app) => Active().FirstOrDefault(p => Matches(p.Manifest, app));

    private static JsonObject Describe(PluginApp app) => new() { ["name"] = app.Name, ["id"] = app.ParsingName, ["target"] = app.Target };

    public async Task<Panel?> PanelAsync(string appKey, PluginApp app, int uiVersion)
    {
        if (For(app) is not { } plugin) return null;
        var result = await PluginRunner.CallAsync(plugin, "panel.get",
            new JsonObject { ["app"] = Describe(app), ["uiVersion"] = uiVersion }, TimeSpan.FromSeconds(10));
        Panel? panel;
        try { panel = result["panel"]?.Deserialize(Json.Default.Panel); }
        catch (JsonException) { panel = null; }
        if (panel?.Title is null || panel.Items is null || panel.Items.Count > 50) throw new PluginException($"{plugin.Manifest.Name} sent a panel that cannot be shown.");
        lock (_offered) _offered[appKey] = panel.Items.Where(i => i.Id is { Length: > 0 and <= 100 }).Select(i => i.Id!).ToHashSet();
        return panel;
    }

    /// <returns>Null when this action was not in the panel last shown for the app.</returns>
    public async Task<ActionOutcome?> ActAsync(string appKey, PluginApp app, string actionId)
    {
        lock (_offered)
        {
            if (!_offered.TryGetValue(appKey, out var ids) || !ids.Contains(actionId)) return null;
        }
        if (For(app) is not { } plugin) return null;
        var result = await PluginRunner.CallAsync(plugin, "panel.action",
            new JsonObject { ["app"] = Describe(app), ["actionId"] = actionId }, TimeSpan.FromSeconds(60));
        return result.Deserialize(Json.Default.ActionOutcome) ?? throw new PluginException($"{plugin.Manifest.Name} did not say what happened.");
    }
}
