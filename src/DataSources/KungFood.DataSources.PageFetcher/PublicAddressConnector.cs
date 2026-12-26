using System.Net;
using System.Net.Sockets;

namespace KungFood.DataSources.PageFetcher;

/// <summary>The connection every guarded fetch makes: only to public addresses, checked on the IP the socket uses after name resolution.</summary>
internal static class PublicAddressConnector
{
    public static bool IsAllowed(IPAddress address, bool allowLoopbackForTests) =>
        AddressPolicy.IsPublic(address)
        || (allowLoopbackForTests && AddressPolicy.IsLoopback(address));

    /// <summary>Resolves the host, and throws <see cref="BlockedAddressException"/> unless every address it has is allowed.</summary>
    public static async Task<IPAddress[]> ResolveAllowedAsync(
        string host,
        bool allowLoopbackForTests,
        CancellationToken cancellationToken
    )
    {
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        if (addresses.Length == 0 || addresses.Any(a => !IsAllowed(a, allowLoopbackForTests)))
            throw new BlockedAddressException();
        return addresses;
    }

    public static async ValueTask<Stream> ConnectAsync(
        DnsEndPoint endPoint,
        bool allowLoopbackForTests,
        CancellationToken cancellationToken
    )
    {
        var addresses = await ResolveAllowedAsync(
            endPoint.Host,
            allowLoopbackForTests,
            cancellationToken
        );

        Exception? last = null;
        foreach (var address in addresses)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
            {
                NoDelay = true,
            };
            try
            {
                await socket.ConnectAsync(
                    new IPEndPoint(address, endPoint.Port),
                    cancellationToken
                );
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException problem)
            {
                socket.Dispose();
                last = problem;
            }
        }

        throw last!;
    }

    public static bool IsBlocked(Exception problem)
    {
        for (var inner = problem; inner is not null; inner = inner.InnerException)
            if (inner is BlockedAddressException)
                return true;
        return false;
    }
}
