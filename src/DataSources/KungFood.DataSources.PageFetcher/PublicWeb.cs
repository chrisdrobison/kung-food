using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using KungFood.Repositories;

namespace KungFood.DataSources.PageFetcher;

/// <summary>Public addresses only, checked by the same resolution when an address is saved and when a connection opens.</summary>
internal sealed class PublicWeb(LoopbackAccess loopback) : IPublicWeb
{
    private const long MaxAnswerBytes = 5 * 1024 * 1024;

    private static readonly TimeSpan ResolveTimeout = TimeSpan.FromSeconds(5);

    public async Task<bool> LeadsToPublicAsync(
        Uri address,
        CancellationToken cancellationToken = default
    )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(ResolveTimeout);
        try
        {
            await PublicAddressConnector.ResolveAllowedAsync(
                address.IdnHost,
                loopback.Allowed,
                deadline.Token
            );
            return true;
        }
        catch (Exception problem)
            when (problem
                    is BlockedAddressException
                        or SocketException
                        or ArgumentException
                        or OperationCanceledException
                && !cancellationToken.IsCancellationRequested
            )
        {
            return false;
        }
    }

    public HttpMessageHandler CreateHandler()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            Credentials = null,
            PreAuthenticate = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectCallback = (context, token) =>
                PublicAddressConnector.ConnectAsync(context.DnsEndPoint, loopback.Allowed, token),
        };
        if (loopback.Allowed)
            handler.SslOptions.RemoteCertificateValidationCallback = AcceptLoopbackStandIn;
        return new SizeLimitedAnswerHandler(MaxAnswerBytes, handler);
    }

    public bool IsRefusal(Exception exception) => PublicAddressConnector.IsBlocked(exception);

    /// <summary>Accepts a certificate that does not validate for a loopback host only, so tests can use an https stand-in.</summary>
    private static bool AcceptLoopbackStandIn(
        object sender,
        System.Security.Cryptography.X509Certificates.X509Certificate? certificate,
        System.Security.Cryptography.X509Certificates.X509Chain? chain,
        SslPolicyErrors errors
    ) =>
        errors == SslPolicyErrors.None
        || (
            sender is SslStream { TargetHostName: var host }
            && (
                host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || (IPAddress.TryParse(host, out var ip) && AddressPolicy.IsLoopback(ip))
            )
        );
}
