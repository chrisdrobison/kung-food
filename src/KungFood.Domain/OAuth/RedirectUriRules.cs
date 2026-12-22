namespace KungFood.Domain.OAuth;

/// <summary>Which redirect addresses a client may register and how a requested one is matched to them.</summary>
public static class RedirectUriRules
{
    public static bool IsLoopbackHost(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || (
            System.Net.IPAddress.TryParse(host.Trim('[', ']'), out var ip)
            && System.Net.IPAddress.IsLoopback(ip)
        );

    /// <summary>The address as a URI when it may be registered: https, or http on a loopback host; never user-info or a fragment.</summary>
    public static Uri? ParseRegistrableUri(string? value)
    {
        if (
            value is not { Length: > 0 and <= 2048 }
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.UserInfo.Length > 0
            || uri.Fragment.Length > 0
            || value.Contains('#')
        )
            return null;

        return
            uri.Scheme == Uri.UriSchemeHttps
            || (uri.Scheme == Uri.UriSchemeHttp && IsLoopbackHost(uri.Host))
            ? uri
            : null;
    }

    public static bool IsLoopback(Uri uri) => IsLoopbackHost(uri.Host);

    /// <summary>
    /// Exact match, except that a registered loopback address with no port matches the same address on any port (RFC 8252).
    /// </summary>
    public static bool Matches(IEnumerable<string> registered, string? requested)
    {
        if (
            !Uri.TryCreate(requested, UriKind.Absolute, out var wanted)
            || wanted.Fragment.Length > 0
        )
            return false;

        foreach (var text in registered)
        {
            if (string.Equals(text, requested, StringComparison.Ordinal))
                return true;
            if (
                Uri.TryCreate(text, UriKind.Absolute, out var own)
                && IsLoopback(own)
                && own.IsDefaultPort
                && IsLoopback(wanted)
                && own.Scheme == wanted.Scheme
                && string.Equals(own.Host, wanted.Host, StringComparison.OrdinalIgnoreCase)
                && own.AbsolutePath == wanted.AbsolutePath
                && own.Query == wanted.Query
            )
                return true;
        }

        return false;
    }
}
