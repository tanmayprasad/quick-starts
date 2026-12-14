using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace QuickStarts.Core;

public static class DataDir
{
    /// <summary>Per-user for now; moves to ProgramData with tight access when the service is installed (Sprint 3).</summary>
    public static string Default =>
        Environment.GetEnvironmentVariable("QUICKSTARTS_DATA_DIR")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickStarts");

    internal static T? Load<T>(string path, JsonTypeInfo<T> type) where T : class =>
        File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllBytes(path), type) : null;

    internal static void Save<T>(string path, T value, JsonTypeInfo<T> type) => Write(path, JsonSerializer.SerializeToUtf8Bytes(value, type));

    /// <summary>Writes through a temporary file so a crash cannot leave a half-written one.</summary>
    internal static void Write(string path, byte[] bytes)
    {
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }
}

public sealed record Identity(string Id, string Name);

/// <summary>This PC's stable id, name and TLS certificate, created on first run.</summary>
public sealed class ServerIdentity : IDisposable
{
    public Identity Info { get; }
    public X509Certificate2 Certificate { get; }
    /// <summary>SHA-256 of the certificate; the phone accepts no other.</summary>
    public string Pin { get; }

    public ServerIdentity(string dir)
    {
        Directory.CreateDirectory(dir);
        var infoPath = Path.Combine(dir, "server.json");
        var info = DataDir.Load(infoPath, Json.Default.Identity);
        if (info == null)
        {
            info = new Identity(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8)), Environment.MachineName);
            DataDir.Save(infoPath, info, Json.Default.Identity);
        }
        Info = info;

        var certPath = Path.Combine(dir, "server.pfx.dat");
        if (!File.Exists(certPath))
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new CertificateRequest("CN=Quick Starts", key, HashAlgorithmName.SHA256);
            using var fresh = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));
            DataDir.Write(certPath, ProtectedData.Protect(fresh.Export(X509ContentType.Pkcs12), null, DataProtectionScope.CurrentUser));
        }
        var pfx = ProtectedData.Unprotect(File.ReadAllBytes(certPath), null, DataProtectionScope.CurrentUser);
        Certificate = X509CertificateLoader.LoadPkcs12(pfx, null);
        Pin = Convert.ToHexString(SHA256.HashData(Certificate.RawData));
    }

    public void Dispose() => Certificate.Dispose();
}

public sealed record Device(string Id, string Name, string TokenHash, DateTimeOffset PairedAt);

/// <summary>Paired phones. Only a hash of each token is kept.</summary>
public sealed class DeviceStore
{
    private readonly object _gate = new();
    private readonly string _path;
    private readonly List<Device> _devices;
    private readonly Dictionary<string, DateTimeOffset> _seen = [];

    public DeviceStore(string dir)
    {
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "devices.json");
        _devices = DataDir.Load(_path, Json.Default.ListDevice) ?? [];
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public (Device Device, string Token) Add(string name)
    {
        var clean = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length == 0) clean = "Phone";
        if (clean.Length > 40) clean = clean[..40];
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var device = new Device(Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8)), clean, Hash(token), DateTimeOffset.UtcNow);
        lock (_gate)
        {
            _devices.Add(device);
            DataDir.Save(_path, _devices, Json.Default.ListDevice);
        }
        return (device, token);
    }

    /// <summary>The device that owns this token, or null. Also records when it was last seen.</summary>
    public Device? Find(string token)
    {
        var hash = Hash(token);
        lock (_gate)
        {
            var device = _devices.Find(d => d.TokenHash == hash);
            if (device != null) _seen[device.Id] = DateTimeOffset.UtcNow;
            return device;
        }
    }

    public bool Remove(string id)
    {
        lock (_gate)
        {
            if (_devices.RemoveAll(d => d.Id == id) == 0) return false;
            DataDir.Save(_path, _devices, Json.Default.ListDevice);
            return true;
        }
    }

    public List<DeviceInfo> List()
    {
        lock (_gate)
            return _devices.Select(d => new DeviceInfo(d.Id, d.Name, d.PairedAt, _seen.TryGetValue(d.Id, out var t) ? t : null)).ToList();
    }
}
