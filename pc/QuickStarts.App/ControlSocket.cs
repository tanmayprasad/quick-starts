using System.Net.WebSockets;
using QuickStarts.Core;

namespace QuickStarts.App;

/// <summary>The receive loop of one phone's control connection (docs/protocol.md, "Control").</summary>
public static class ControlSocket
{
    /// <summary>A phone that says nothing, not even a ping, for this long is let go.</summary>
    public static readonly TimeSpan Silence = TimeSpan.FromSeconds(45);

    /// <summary>How often the switch is looked at while connected, so turning it off takes effect at once.</summary>
    public static readonly TimeSpan WatchEvery = TimeSpan.FromSeconds(2);

    private const int BadFramesAllowed = 10;
    private static readonly byte[] Ready = "{\"t\":\"ready\",\"v\":1}"u8.ToArray();

    /// <summary>Runs until the phone leaves, goes quiet, sends too much nonsense, or <paramref name="allowed"/> turns false.</summary>
    public static async Task RunAsync(WebSocket socket, IInputSink sink, Func<bool> allowed, CancellationToken ct, TimeSpan? silence = null, TimeSpan? watch = null)
    {
        var session = new ControlSession(sink);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        var limit = silence ?? Silence;
        var watcher = Task.Run(async () =>
        {
            try
            {
                using var timer = new PeriodicTimer(watch ?? WatchEvery);
                while (await timer.WaitForNextTickAsync(stop.Token))
                    if (!allowed()) { await stop.CancelAsync(); return; }
            }
            catch (OperationCanceledException) { }
        }, CancellationToken.None);

        var buffer = new byte[ControlParser.MaxFrameBytes + 1];
        var ready = false;
        var bad = 0;
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                timeout.CancelAfter(limit);
                var result = await socket.ReceiveAsync(buffer, timeout.Token);
                if (result.MessageType == WebSocketMessageType.Close) break;
                if (result.MessageType != WebSocketMessageType.Text || !result.EndOfMessage)
                {
                    await CloseAsync(socket, WebSocketCloseStatus.InvalidPayloadData);
                    break;
                }
                var command = ControlParser.Parse(buffer.AsSpan(0, result.Count), out _);
                if (command == null)
                {
                    if (++bad > BadFramesAllowed) { await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation); break; }
                    continue;
                }
                if (!ready)
                {
                    if (command is not HelloCommand { Version: ControlParser.Version })
                    {
                        await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation);
                        break;
                    }
                    ready = true;
                    await socket.SendAsync(Ready, WebSocketMessageType.Text, true, CancellationToken.None);
                    continue;
                }
                if (command is not (PingCommand or HelloCommand)) session.Apply(command);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            // Whatever the reason it ended, nothing is left pressed.
            session.ReleaseAll();
            await stop.CancelAsync();
            await watcher;
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived) await CloseAsync(socket, WebSocketCloseStatus.NormalClosure);
        }
    }

    private static async Task CloseAsync(WebSocket socket, WebSocketCloseStatus status)
    {
        try
        {
            // The full goodbye, so the phone reads why before the connection goes; but never wait long for a phone that has vanished.
            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await socket.CloseAsync(status, null, wait.Token);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
    }
}
