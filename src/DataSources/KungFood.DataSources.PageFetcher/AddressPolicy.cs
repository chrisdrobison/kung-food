using System.Net;
using System.Net.Sockets;

namespace KungFood.DataSources.PageFetcher;

/// <summary>Tells an address a page may be fetched from, a public one, from every other kind.</summary>
internal static class AddressPolicy
{
    public static bool IsPublic(IPAddress address) =>
        address.AddressFamily switch
        {
            AddressFamily.InterNetwork => IsPublicV4(address.GetAddressBytes()),
            AddressFamily.InterNetworkV6 => IsPublicV6(address.GetAddressBytes()),
            _ => false,
        };

    public static bool IsLoopback(IPAddress address) =>
        IPAddress.IsLoopback(address)
        || (
            address.AddressFamily == AddressFamily.InterNetworkV6
            && ExtractEmbeddedV4(address.GetAddressBytes()) is { } v4
            && v4[0] == 127
        );

    private static bool IsPublicV4(byte[] a) =>
        a[0] switch
        {
            0 or 10 or 127 => false,
            100 => a[1] is < 64 or > 127,
            169 => a[1] != 254,
            172 => a[1] is < 16 or > 31,
            192 => !(a is [_, 0, 0, _] || a is [_, 0, 2, _] || a is [_, 88, 99, _] || a[1] == 168),
            198 => !(a[1] is 18 or 19 || a is [_, 51, 100, _]),
            203 => !(a is [_, 0, 113, _]),
            >= 224 => false,
            _ => true,
        };

    private static bool IsPublicV6(byte[] a)
    {
        if (ExtractEmbeddedV4(a) is { } v4)
            return IsPublicV4(v4);

        // Global unicast is 2000::/3. Within it, the IETF protocol block (Teredo among it) and the documentation ranges stay out.
        if ((a[0] & 0xE0) != 0x20)
            return false;
        if (a[0] == 0x20 && a[1] == 0x01 && a[2] < 0x02)
            return false;
        if (a[0] == 0x20 && a[1] == 0x01 && a[2] == 0x0D && a[3] == 0xB8)
            return false;
        return !(a[0] == 0x3F && a[1] == 0xFF && (a[2] & 0xF0) == 0);
    }

    /// <summary>Extracts the IPv4 address wrapped by a mapped, NAT64 or 6to4 IPv6 address.</summary>
    private static byte[]? ExtractEmbeddedV4(byte[] a)
    {
        var upperZero = a.AsSpan(0, 10).IndexOfAnyExcept((byte)0) < 0;
        if (upperZero && a[10] == 0xFF && a[11] == 0xFF)
            return a[12..];
        if (
            a[0] == 0x00
            && a[1] == 0x64
            && a[2] == 0xFF
            && a[3] == 0x9B
            && a.AsSpan(4, 8).IndexOfAnyExcept((byte)0) < 0
        )
            return a[12..];
        if (a[0] == 0x20 && a[1] == 0x02)
            return a[2..6];
        return null;
    }
}
