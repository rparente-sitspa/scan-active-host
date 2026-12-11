using System.Net.NetworkInformation;
using System.Net.Sockets;
using IpMonitor.Core.Networking;

namespace IpMonitor.Core.Probing;

public sealed class LocalInterfaces : ILocalInterfaces
{
    public IReadOnlyList<uint> GetIpv4Addresses() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(i => i.OperationalStatus == OperationalStatus.Up)
            .SelectMany(i => i.GetIPProperties().UnicastAddresses)
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => Ipv4.Parse(a.Address.ToString()))
            .Distinct()
            .ToList();
}
