using System.Runtime.InteropServices;

namespace QuickStarts.App;

/// <summary>
/// Announces the PC as <c>_quickstarts._tcp</c> through Windows' own mDNS service, so no discovery traffic is handled
/// in this process.
/// </summary>
public sealed unsafe partial class Discovery : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RegisterRequest
    {
        public uint Version, InterfaceIndex;
        public nint Instance;
        public delegate* unmanaged<uint, nint, nint, void> Completed;
        public nint Context, Credentials;
        public int Unicast;
    }

    [LibraryImport("dnsapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint DnsServiceConstructInstance(string serviceName, string hostName, nint ip4, nint ip6,
        ushort port, ushort priority, ushort weight, uint properties, nint* keys, nint* values);

    [LibraryImport("dnsapi.dll")] private static partial uint DnsServiceRegister(RegisterRequest* request, nint cancel);
    [LibraryImport("dnsapi.dll")] private static partial uint DnsServiceDeRegister(RegisterRequest* request, nint cancel);
    [LibraryImport("dnsapi.dll")] private static partial void DnsServiceFreeInstance(nint instance);

    private readonly nint _instance;
    private RegisterRequest* _request;

    public bool Registered { get; }

    public Discovery(string name, int port, IReadOnlyDictionary<string, string> text)
    {
        var keys = text.Keys.Select(Marshal.StringToHGlobalUni).ToArray();
        var values = text.Values.Select(Marshal.StringToHGlobalUni).ToArray();
        var label = new string(name.Where(c => !char.IsControl(c) && c != '.').ToArray());
        fixed (nint* k = keys)
        fixed (nint* v = values)
            _instance = DnsServiceConstructInstance($"{label}._quickstarts._tcp.local", $"{Environment.MachineName}.local",
                0, 0, (ushort)port, 0, 0, (uint)keys.Length, k, v);
        foreach (var p in keys.Concat(values)) Marshal.FreeHGlobal(p);   // the instance holds its own copies
        if (_instance == 0) return;

        _request = (RegisterRequest*)NativeMemory.AllocZeroed((nuint)sizeof(RegisterRequest));
        *_request = new RegisterRequest { Version = 1, Instance = _instance, Completed = &Completed };
        Registered = DnsServiceRegister(_request, 0) == 9506 /* request pending */;
    }

    [UnmanagedCallersOnly]
    private static void Completed(uint status, nint context, nint instance)
    {
        if (instance != 0) DnsServiceFreeInstance(instance);
    }

    public void Dispose()
    {
        // The request memory stays allocated: the completion may still arrive, and this runs only at exit.
        if (Registered) DnsServiceDeRegister(_request, 0);
    }
}
