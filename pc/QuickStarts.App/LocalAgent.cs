using QuickStarts.Core;
using QuickStarts.Core.Plugins;

namespace QuickStarts.App;

/// <summary>What the network side needs from the signed-in user's session.</summary>
public interface IAgent
{
    /// <summary>Null when nobody is signed in.</summary>
    Task<IpcReply?> SendAsync(IpcRequest request, CancellationToken ct = default);
}

public sealed class LocalAgent(Catalogue catalogue, Actions actions, PluginHost plugins) : IAgent
{
    private readonly GroupRunner _groups = new(new GroupActions(catalogue, actions, plugins));

    public Task<IpcReply?> SendAsync(IpcRequest request, CancellationToken ct = default) =>
        // Closing waits for windows and a scan waits for the helper: keep both off the request threads.
        Task.Run<IpcReply?>(() => request.Cmd switch
        {
            "panel" or "action" => PluginAsync(request),
            "group" => GroupAsync(request),
            _ => Task.FromResult<IpcReply?>(Handle(request)),
        }, ct);

    /// <summary>Flag closes the group instead of starting it.</summary>
    private async Task<IpcReply?> GroupAsync(IpcRequest request)
    {
        if (catalogue.Group(request.Arg ?? "") is not { } group) return new IpcReply(false);
        return await _groups.RunAsync(group, request.Flag) is { } results
            ? new IpcReply(true, Results: results)
            : new IpcReply(false, Message: "busy");
    }

    private async Task<IpcReply?> PluginAsync(IpcRequest request)
    {
        var id = request.Arg ?? "";
        if (catalogue.ForPlugin(id) is not { } app) return new IpcReply(false);
        try
        {
            if (request.Cmd == "panel")
                return await plugins.PanelAsync(id, app, request.Number) is { } panel ? new IpcReply(true, Panel: panel) : new IpcReply(false);

            if (await plugins.ActAsync(id, app, request.Arg2 ?? "") is not { } outcome) return new IpcReply(false);
            var result = outcome.Launch ? actions.Start(id) : "done";
            return new IpcReply(result != null, Data: result, Message: outcome.Message);
        }
        catch (PluginException e)
        {
            return new IpcReply(false, Message: e.Message);
        }
        catch (Exception e)
        {
            Console.WriteLine($"{request.Cmd} failed: {e.Message}");
            return new IpcReply(false);
        }
    }

    private IpcReply Handle(IpcRequest request)
    {
        try
        {
            return request.Cmd switch
            {
                "ping" => new IpcReply(true),
                "power" => new IpcReply(Power.Run(request.Arg ?? "")),
                // Asked every few seconds while the phone app is on screen: windows only, no app scan.
                "running" => new IpcReply(true, Ids: [.. actions.Running(refresh: false)], Data: catalogue.Revision()),
                // The same, plus the apps running with no window (the tray).
                "activity" => ActivityReply(refresh: false),
                "groups" => new IpcReply(true, Groups: catalogue.Groups()),
                "shortcuts" => new IpcReply(true, Shortcuts: catalogue.Shortcuts()),
                "layout" => new IpcReply(true, Layout: catalogue.Layout()),
                "apps" => AppsReply(),
                "start" => Result(actions.Start(request.Arg ?? "")),
                "close" => Result(actions.Close(request.Arg ?? "", request.Flag)),
                "pin" => new IpcReply(catalogue.Pin(request.Arg ?? "", request.Flag)),
                "icon" => catalogue.Icon(request.Arg ?? "") is { } png ? new IpcReply(true, Bytes: png) : new IpcReply(false),
                _ => new IpcReply(false),
            };
        }
        catch (Exception e)
        {
            Console.WriteLine($"{request.Cmd} failed: {e.Message}");
            return new IpcReply(false);
        }
    }

    private IpcReply ActivityReply(bool refresh)
    {
        var (running, background) = actions.Activity(refresh);
        return new IpcReply(true, Ids: [.. running], Background: [.. background], Data: catalogue.Revision());
    }

    private IpcReply AppsReply()
    {
        var (running, background) = actions.Activity();
        return new IpcReply(true, Apps: catalogue.Snapshot(running, background));
    }

    private static IpcReply Result(string? result) => new(result != null, Data: result);
}

internal sealed class GroupActions(Catalogue catalogue, Actions actions, PluginHost plugins) : IGroupActions
{
    public string? Name(string appId) => catalogue.ForPlugin(appId)?.Name;
    public bool IsOpen(string appId) => actions.IsOpen(appId);
    public string? Start(string appId) => actions.Start(appId);
    public string? Close(string appId) => actions.Close(appId, force: false);

    public async Task<ActionOutcome?> ChooseAsync(string appId, string actionId)
    {
        if (catalogue.ForPlugin(appId) is not { } app) return null;
        // The host only accepts a choice the plugin has just offered, so ask for the panel first.
        if (await plugins.PanelAsync(appId, app, 1) == null) return null;
        return await plugins.ActAsync(appId, app, actionId);
    }
}
