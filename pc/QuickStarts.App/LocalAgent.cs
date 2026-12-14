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
    public Task<IpcReply?> SendAsync(IpcRequest request, CancellationToken ct = default) =>
        // Closing waits for windows and a scan waits for the helper: keep both off the request threads.
        Task.Run<IpcReply?>(() => request.Cmd is "panel" or "action" ? PluginAsync(request) : Task.FromResult<IpcReply?>(Handle(request)), ct);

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
                // Asked every few seconds while the phone app is on screen: windows only, no app scan.
                "running" => new IpcReply(true, Ids: [.. actions.Running(refresh: false)]),
                "apps" => new IpcReply(true, Apps: catalogue.Snapshot(actions.Running())),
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

    private static IpcReply Result(string? result) => new(result != null, Data: result);
}
