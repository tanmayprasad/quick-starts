using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace QuickStarts.Core;

/// <summary>Named-pipe framing: 4-byte length, then UTF-8 JSON.</summary>
public static class Ipc
{
    private const int MaxBytes = 8 * 1024 * 1024;

    public static string AdminPipe => Environment.GetEnvironmentVariable("QUICKSTARTS_ADMIN_PIPE") ?? "quickstarts.admin";

    public static async Task WriteAsync<T>(Stream stream, T value, JsonTypeInfo<T> type, CancellationToken ct = default)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(value, type);
        var length = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, body.Length);
        await stream.WriteAsync(length, ct);
        await stream.WriteAsync(body, ct);
        await stream.FlushAsync(ct);
    }

    public static async Task<T> ReadAsync<T>(Stream stream, JsonTypeInfo<T> type, CancellationToken ct = default)
    {
        var length = new byte[4];
        await stream.ReadExactlyAsync(length, ct);
        var size = BinaryPrimitives.ReadInt32LittleEndian(length);
        if (size is <= 0 or > MaxBytes) throw new InvalidDataException($"Bad message length {size}");
        var body = new byte[size];
        await stream.ReadExactlyAsync(body, ct);
        return JsonSerializer.Deserialize(body, type) ?? throw new InvalidDataException("Empty message");
    }
}
