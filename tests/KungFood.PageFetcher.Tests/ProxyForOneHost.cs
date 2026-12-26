using System.Net;

namespace KungFood.PageFetcher.Tests;

/// <summary>Sends calls to one host through a proxy and leaves every other alone, so tests running beside it are not affected.</summary>
internal sealed class ProxyForOneHost(string host, Uri proxy) : IWebProxy
{
    public ICredentials? Credentials { get; set; }

    public Uri GetProxy(Uri destination) => IsBypassed(destination) ? destination : proxy;

    public bool IsBypassed(Uri destination) => destination.Host != host;
}
