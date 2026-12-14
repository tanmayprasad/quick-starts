using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace QuickStarts.App;

public static class Network
{
    private static IEnumerable<NetworkInterface> Adapters() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                    n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel));

    private static IEnumerable<NetworkInterface> Physical() =>
        Adapters().Where(n => !new[] { "virtual", "hyper-v", "vmware", "virtualbox", "vethernet" }
            .Any(v => n.Description.Contains(v, StringComparison.OrdinalIgnoreCase) || n.Name.Contains(v, StringComparison.OrdinalIgnoreCase)));

    public static string[] Addresses() => Physical()
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
        .Select(a => a.Address.ToString()).ToArray();

    public static string[] MacAddresses() => Physical()
        .Select(n => n.GetPhysicalAddress().GetAddressBytes())
        .Where(b => b.Length == 6)
        .Select(b => string.Join(':', b.Select(x => x.ToString("X2")))).ToArray();

    /// <summary>True for this PC and for addresses on a subnet one of its adapters is on.</summary>
    public static bool IsLocal(IPAddress? remote)
    {
        if (remote == null) return false;
        if (remote.IsIPv4MappedToIPv6) remote = remote.MapToIPv4();
        if (IPAddress.IsLoopback(remote) || remote.IsIPv6LinkLocal) return true;
        if (remote.AddressFamily != AddressFamily.InterNetwork) return false;
        return Adapters().SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Any(a => SameSubnet(remote, a.Address, a.IPv4Mask));
    }

    public static bool SameSubnet(IPAddress a, IPAddress b, IPAddress mask)
    {
        byte[] x = a.GetAddressBytes(), y = b.GetAddressBytes(), m = mask.GetAddressBytes();
        if (m.All(v => v == 0)) return false;
        for (var i = 0; i < 4; i++)
            if ((x[i] & m[i]) != (y[i] & m[i])) return false;
        return true;
    }
}
