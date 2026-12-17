namespace KungFood.Web.Hosting;

/// <summary>The site's own address, the first of <c>Passkeys:Origins</c>. Absolute addresses are made from it and never from the request's Host.</summary>
internal static class PublicOrigin
{
    public static string From(IConfiguration configuration) =>
        configuration.GetSection("Passkeys:Origins").Get<string[]>() is { Length: > 0 } origins
            ? origins[0].TrimEnd('/')
            : throw new InvalidOperationException("Configuration 'Passkeys:Origins' is missing.");
}
