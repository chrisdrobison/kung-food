namespace KungFood.Web.Auth;

/// <summary>The Google client the owner created in Google Cloud, read from configuration.</summary>
internal sealed record GoogleSettings(string ClientId, string ClientSecret, string Authority)
{
    public const string DefaultAuthority = "https://accounts.google.com";

    /// <summary>Null when Google is not configured. Half a configuration is a mistake and fails startup.</summary>
    public static GoogleSettings? From(IConfiguration configuration)
    {
        var clientId = configuration["Google:ClientId"];
        var clientSecret = configuration["Google:ClientSecret"];
        if (string.IsNullOrWhiteSpace(clientId) && string.IsNullOrWhiteSpace(clientSecret))
            return null;

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            throw new InvalidOperationException(
                "Configuration 'Google:ClientId' and 'Google:ClientSecret' must be set together."
            );

        var authority = configuration["Google:Authority"];
        return new GoogleSettings(
            clientId,
            clientSecret,
            string.IsNullOrWhiteSpace(authority) ? DefaultAuthority : authority.TrimEnd('/')
        );
    }
}
