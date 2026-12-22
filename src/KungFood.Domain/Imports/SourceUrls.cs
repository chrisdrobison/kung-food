namespace KungFood.Domain.Imports;

/// <summary>The form of a web address in which two spellings of one page compare equal.</summary>
public static class SourceUrls
{
    private static readonly string[] TrackingNames =
    [
        "fbclid",
        "gclid",
        "mc_cid",
        "mc_eid",
        "igshid",
        "ref",
    ];

    public static string Canonicalise(Uri url)
    {
        var scheme = url.Scheme is "http" or "https" ? "https" : url.Scheme;
        var host = url.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
            host = host[4..];
        var port = url.IsDefaultPort ? "" : $":{url.Port}";
        var path = url.AbsolutePath.TrimEnd('/');
        var query = url
            .Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(pair => !IsTracking(pair))
            .Order(StringComparer.Ordinal)
            .ToArray();
        var queryText = query.Length > 0 ? "?" + string.Join('&', query) : "";
        return $"{scheme}://{host}{port}{path}{queryText}";
    }

    private static bool IsTracking(string pair)
    {
        var name = pair.Split('=', 2)[0];
        return name.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)
            || TrackingNames.Contains(name, StringComparer.OrdinalIgnoreCase);
    }
}
