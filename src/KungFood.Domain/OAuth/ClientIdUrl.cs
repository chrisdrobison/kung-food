namespace KungFood.Domain.OAuth;

/// <summary>
/// The rules for a client_id that is the address of a Client ID Metadata Document: https, a path, no fragment,
/// no user-info, the default port and a host the server allows.
/// </summary>
public static class ClientIdUrl
{
    public const int MaxLength = 2048;

    public static Uri? Parse(string? clientId, IReadOnlyCollection<string> allowedHosts)
    {
        if (
            clientId is not { Length: > 0 and <= MaxLength }
            || !Uri.TryCreate(clientId, UriKind.Absolute, out var url)
            || url.Scheme != Uri.UriSchemeHttps
            || !url.IsDefaultPort
            || url.UserInfo.Length > 0
            || url.Fragment.Length > 0
            || clientId.Contains('#')
            || url.AbsolutePath is "" or "/"
            || HasDotSegment(url.AbsolutePath, clientId)
            || !allowedHosts.Contains(url.IdnHost, StringComparer.OrdinalIgnoreCase)
        )
            return null;

        return url;
    }

    private static bool HasDotSegment(string normalised, string given) =>
        given.Split('?')[0].Split('/').Any(s => s is "." or "..")
        || normalised.Split('/').Any(s => s is "." or "..");
}
