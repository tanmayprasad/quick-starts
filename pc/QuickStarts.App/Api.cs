using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using QuickStarts.Core;

namespace QuickStarts.App;

public sealed record ApiServices(ServerIdentity Identity, DeviceStore Devices, PairingSecrets Pairing, IAgent Agent)
{
    public Throttle Throttle { get; } = new();
    private bool _paused;
    private string? _pausePath;

    /// <summary>When set, a pause is kept in this file, so that it survives a restart.</summary>
    public string? PausePath
    {
        get => _pausePath;
        init
        {
            _pausePath = value;
            _paused = value != null && File.Exists(value);
        }
    }

    /// <summary>Set from the tray menu: paired phones are refused until resumed.</summary>
    public bool Paused
    {
        get => _paused;
        set
        {
            _paused = value;
            if (_pausePath == null) return;
            try
            {
                if (value) File.WriteAllText(_pausePath, "paused");
                else File.Delete(_pausePath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}

/// <summary>The only network listener. Implements docs/protocol.md.</summary>
public static class Api
{
    /// <param name="port">0 picks a free port (read it from <c>app.Urls</c> after start).</param>
    public static WebApplication Build(ApiServices s, int port, bool loopbackOnly = false)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().UseKestrelHttpsConfiguration();
        builder.Services.AddRoutingCore();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.Limits.MaxRequestBodySize = 4 * 1024;
            k.Limits.MaxConcurrentConnections = 64;   // a few phones use a handful; this stops one device holding thousands
            var address = loopbackOnly ? System.Net.IPAddress.Loopback : System.Net.IPAddress.Any;
            k.Listen(address, port, l => l.UseHttps(s.Identity.Certificate));
        });
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, Json.Default));
        var app = builder.Build();

        // Hand memory back once the phone has been quiet for a while. A one-shot timer: nothing runs while idle.
        var quiet = new Timer(_ => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true));
        app.Lifetime.ApplicationStopped.Register(quiet.Dispose);

        app.Use(async (context, next) =>
        {
            var ip = context.Connection.RemoteIpAddress;
            var client = ip?.ToString() ?? "";
            if (!Network.IsLocal(ip)) { await Fail(context, 403, "notLocal", "Only devices on this network are allowed."); return; }
            if (s.Throttle.IsLocked(client)) { await Fail(context, 429, "tooMany", "Too many failed attempts. Wait a minute."); return; }
            if (context.Request.Path != "/api/v1/pair")
            {
                var header = context.Request.Headers.Authorization.ToString();
                if (!header.StartsWith("Bearer ", StringComparison.Ordinal) || s.Devices.Find(header[7..]) == null)
                {
                    s.Throttle.Fail(client);
                    await Fail(context, 401, "notPaired", "This phone is not paired with the PC.");
                    return;
                }
                s.Throttle.Success(client);
                if (s.Paused) { await Fail(context, 423, "paused", "Remote control is paused on the PC."); return; }
            }
            context.Response.Headers.CacheControl = "no-store";
            await next(context);
            quiet.Change(TimeSpan.FromSeconds(10), Timeout.InfiniteTimeSpan);
        });

        app.MapPost("/api/v1/pair", (PairRequest request, HttpContext context) =>
        {
            if (!s.Pairing.TryUse(request.Secret))
            {
                s.Throttle.Fail(context.Connection.RemoteIpAddress?.ToString() ?? "");
                return Problem(403, "badSecret", "That code has expired or was already used. Show a new one on the PC.");
            }
            var (device, token) = s.Devices.Add(request.DeviceName ?? "");
            return Results.Json(new PairResponse(device.Id, token), Json.Default.PairResponse);
        });

        app.MapGet("/api/v1/status", async (CancellationToken ct) =>
        {
            var reply = await s.Agent.SendAsync(new IpcRequest("ping"), ct);
            var session = reply == null ? "signedOut" : "active";
            return Results.Json(new StatusResponse(s.Identity.Info.Name, s.Identity.Info.Id, session), Json.Default.StatusResponse);
        });

        app.MapGet("/api/v1/apps", async (CancellationToken ct) =>
        {
            var reply = await s.Agent.SendAsync(new IpcRequest("apps"), ct);
            return reply?.Apps is { } apps ? Results.Json(apps, Json.Default.ListAppInfo) : NotSignedIn();
        });

        app.MapGet("/api/v1/running", async (HttpContext context, CancellationToken ct) =>
        {
            var reply = await s.Agent.SendAsync(new IpcRequest("running"), ct);
            if (reply?.Ids is not { } ids) return NotSignedIn();
            if (reply.Data is { } revision) context.Response.Headers["X-Revision"] = revision;
            return Results.Json(ids, Json.Default.ListString);
        });

        app.MapPost("/api/v1/power", async (PowerRequest request, CancellationToken ct) =>
        {
            if (request.Action is not ("lock" or "restart" or "shutdown")) return Problem(400, "unknownAction", "This PC cannot do that.");
            var reply = await s.Agent.SendAsync(new IpcRequest("power", request.Action), ct);
            return reply == null ? NotSignedIn() : reply.Ok ? Results.Ok() : Problem(500, "powerFailed", "Windows did not accept it.");
        });

        app.MapGet("/api/v1/groups", async (CancellationToken ct) =>
        {
            var reply = await s.Agent.SendAsync(new IpcRequest("groups"), ct);
            return reply?.Groups is { } groups ? Results.Json(groups, Json.Default.ListGroupInfo) : NotSignedIn();
        });

        app.MapPost("/api/v1/groups/{id}/start", (string id, CancellationToken ct) => Group(s, id, close: false, ct));
        app.MapPost("/api/v1/groups/{id}/close", (string id, CancellationToken ct) => Group(s, id, close: true, ct));

        app.MapGet("/api/v1/apps/{id}/icon", async (string id, CancellationToken ct) =>
        {
            var reply = await s.Agent.SendAsync(new IpcRequest("icon", id), ct);
            if (reply == null) return NotSignedIn();
            return reply.Bytes is { } png
                ? Results.Bytes(png, "image/png")
                : Problem(404, "noIcon", "No icon for this app.");
        });

        app.MapPost("/api/v1/apps/{id}/start", async (string id, CancellationToken ct) =>
            Outcome(await s.Agent.SendAsync(new IpcRequest("start", id), ct), "Windows could not start this app."));

        app.MapPost("/api/v1/apps/{id}/close", async (string id, CloseRequest request, CancellationToken ct) =>
            Outcome(await s.Agent.SendAsync(new IpcRequest("close", id, request.Force), ct), "This app is not on the PC any more."));

        app.MapPut("/api/v1/apps/{id}/pin", async (string id, PinRequest request, CancellationToken ct) =>
        {
            var reply = await s.Agent.SendAsync(new IpcRequest("pin", id, request.Pinned), ct);
            return reply == null ? NotSignedIn() : reply.Ok ? Results.Ok() : Problem(404, "unknownApp", "This app is not on the PC any more.");
        });

        app.MapGet("/api/v1/apps/{id}/panel", async (string id, int? ui, CancellationToken ct) =>
        {
            var reply = await s.Agent.SendAsync(new IpcRequest("panel", id, Number: ui ?? 1), ct);
            if (reply == null) return NotSignedIn();
            return reply.Panel is { } panel ? Results.Json(panel, Json.Default.Panel)
                : Problem(404, "noPanel", reply.Message ?? "This app has no extra options.");
        });

        app.MapPost("/api/v1/apps/{id}/panel/actions/{actionId}", async (string id, string actionId, CancellationToken ct) =>
        {
            var reply = await s.Agent.SendAsync(new IpcRequest("action", id, Arg2: actionId), ct);
            if (reply == null) return NotSignedIn();
            return reply is { Ok: true, Data: { } result } ? Results.Json(new ActionResult(result, reply.Message), Json.Default.ActionResult)
                : Problem(404, "actionFailed", reply.Message ?? "That choice is no longer offered. Open it again.");
        });

        return app;
    }

    private static async Task<IResult> Group(ApiServices s, string id, bool close, CancellationToken ct)
    {
        var reply = await s.Agent.SendAsync(new IpcRequest("group", id, close), ct);
        if (reply == null) return NotSignedIn();
        if (reply.Results is { } results) return Results.Json(results, Json.Default.ListGroupResult);
        return reply.Message == "busy"
            ? Problem(409, "busy", "That group is already being started or closed.")
            : Problem(404, "unknownGroup", "This group is not on the PC any more.");
    }

    private static IResult Outcome(IpcReply? reply, string failure) =>
        reply == null ? NotSignedIn()
        : reply is { Ok: true, Data: { } result } ? Results.Json(new ActionResult(result), Json.Default.ActionResult)
        : Problem(404, "failed", failure);

    private static IResult NotSignedIn() => Problem(409, "notSignedIn", "Nobody is signed in on the PC.");

    private static IResult Problem(int status, string error, string message) =>
        Results.Json(new ApiError(error, message), Json.Default.ApiError, statusCode: status);

    private static Task Fail(HttpContext context, int status, string error, string message)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new ApiError(error, message), Json.Default.ApiError);
    }
}
