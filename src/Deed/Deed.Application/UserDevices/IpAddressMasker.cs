using System.Net;

namespace Deed.Application.UserDevices;

internal static class IpAddressMasker
{
    private const int Ipv6KeptBytes = 6;

    internal static string? Mask(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var first = value.Split(',', 2)[0].Trim();

        if (!IPAddress.TryParse(first, out var address))
        {
            return null;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        var bytes = address.GetAddressBytes();

        if (bytes.Length == 4)
        {
            return $"{bytes[0]}.{bytes[1]}.{bytes[2]}.x";
        }

        Array.Clear(bytes, Ipv6KeptBytes, bytes.Length - Ipv6KeptBytes);

        return new IPAddress(bytes).ToString();
    }
}
