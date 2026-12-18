using System.Net;
using System.Net.Sockets;

namespace HwoodiwissReverseProxy.Features.BotDefence.Tracking;

internal static class ClientKeyResolver
{
    public const string Unknown = "unknown";

    /// <summary>Uses the configured header when it holds exactly one valid IP address, otherwise the connection's peer address.</summary>
    public static IPAddress? ResolveAddress(HttpContext context, string? ipHeader)
    {
        if (ipHeader is not null
            && context.Request.Headers.TryGetValue(ipHeader, out var values)
            && values.Count == 1
            && IPAddress.TryParse(values[0], out var forwarded))
        {
            return forwarded;
        }

        return context.Connection.RemoteIpAddress;
    }

    /// <summary>Collapses IPv4-mapped addresses to IPv4, and IPv6 addresses to their /64 so a scanner can't rotate within a prefix.</summary>
    public static string GetKey(IPAddress? address)
    {
        if (address is null)
        {
            return Unknown;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        Span<byte> bytes = stackalloc byte[16];
        if (!address.TryWriteBytes(bytes, out _))
        {
            return address.ToString();
        }

        bytes[8..].Clear();
        return new IPAddress(bytes).ToString() + "/64";
    }

    public static bool TryParseNetwork(string value, out IPNetwork network)
    {
        if (IPNetwork.TryParse(value, out network))
        {
            return true;
        }

        if (IPAddress.TryParse(value, out var address))
        {
            network = new IPNetwork(address, address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128);
            return true;
        }

        return false;
    }

    public static bool IsInAny(IPNetwork[] networks, IPAddress? address)
    {
        if (address is null || networks.Length == 0)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        foreach (var network in networks)
        {
            if (network.Contains(address))
            {
                return true;
            }
        }

        return false;
    }
}
