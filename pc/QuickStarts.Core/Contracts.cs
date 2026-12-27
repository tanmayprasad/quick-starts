using System.Text.Json.Serialization;
using QuickStarts.Core.Plugins;

namespace QuickStarts.Core;

// Wire types for the phone (see docs/protocol.md) and for the named pipes between the PC parts.

/// <remarks>
/// <c>Added</c> and <c>LastUsed</c> are Unix seconds (0 when unknown, or never used). <c>Background</c> is an app running with no
/// window, such as one in the tray. All three were added later and default so older phones simply ignore them.
/// </remarks>
public sealed record AppInfo(string Id, string Name, string Kind, string IconHash, bool Pinned = false, bool Running = false, bool HasPanel = false, string Category = "other",
    long Added = 0, long LastUsed = 0, bool Background = false);

/// <summary>The apps open with a window, and the apps running with none (in the tray).</summary>
public sealed record ActivityInfo(List<string> Running, List<string> Background);

public sealed record CloseRequest(bool Force);
public sealed record PinRequest(bool Pinned);
public sealed record PowerRequest(string Action);
public sealed record ActionResult(string Result, string? Message = null);

public sealed record PairingCode(int V, string Id, string Name, string[] Hosts, int Port, string Pin, string Secret, string[] Mac);

public sealed record PairRequest(string Secret, string DeviceName);
public sealed record PairResponse(string DeviceId, string Token);
public sealed record StatusResponse(string Name, string Id, string Session);
public sealed record ApiError(string Error, string Message);

public sealed record DeviceInfo(string Id, string Name, DateTimeOffset PairedAt, DateTimeOffset? LastSeen);

public sealed record IpcRequest(string Cmd, string? Arg = null, bool Flag = false, string? Arg2 = null, int Number = 0);

public sealed record IpcReply(
    bool Ok,
    List<AppInfo>? Apps = null,
    string? Data = null,
    PairingCode? Code = null,
    List<DeviceInfo>? Devices = null,
    bool Paused = false,
    byte[]? Bytes = null,
    Panel? Panel = null,
    string? Message = null,
    List<string>? Ids = null,
    List<GroupInfo>? Groups = null,
    List<GroupResult>? Results = null,
    List<ShortcutDef>? Shortcuts = null, ControlLayout? Layout = null, List<string>? Background = null);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<AppInfo>))]
[JsonSerializable(typeof(ActivityInfo))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(PairingCode))]
[JsonSerializable(typeof(CloseRequest))]
[JsonSerializable(typeof(PinRequest))]
[JsonSerializable(typeof(PowerRequest))]
[JsonSerializable(typeof(ActionResult))]
[JsonSerializable(typeof(PairRequest))]
[JsonSerializable(typeof(PairResponse))]
[JsonSerializable(typeof(StatusResponse))]
[JsonSerializable(typeof(ApiError))]
[JsonSerializable(typeof(IpcRequest))]
[JsonSerializable(typeof(IpcReply))]
[JsonSerializable(typeof(List<Device>))]
[JsonSerializable(typeof(Customizations))]
[JsonSerializable(typeof(ScanResult))]
[JsonSerializable(typeof(PluginManifest))]
[JsonSerializable(typeof(Panel))]
[JsonSerializable(typeof(ActionOutcome))]
[JsonSerializable(typeof(List<InstalledPlugin>))]
[JsonSerializable(typeof(Identity))]
[JsonSerializable(typeof(List<AppGroup>))]
[JsonSerializable(typeof(List<GroupInfo>))]
[JsonSerializable(typeof(List<GroupResult>))]
[JsonSerializable(typeof(List<ShortcutDef>))]
[JsonSerializable(typeof(ControlLayout))]
public sealed partial class Json : JsonSerializerContext;
