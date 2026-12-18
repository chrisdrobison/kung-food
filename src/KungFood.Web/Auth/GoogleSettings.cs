namespace KungFood.Web.Auth;

/// <summary>The Google client the owner created in Google Cloud, read from configuration.</summary>
internal sealed record GoogleSettings(string ClientId, string ClientSecret, string Authority)
{
    /// <summary>Null when Google is not configured. Half a configuration is a mistake and fails startup.</summary>
    public static GoogleSettings? From(IConfiguration configuration)
    {
        var options = configuration
            .GetSection(GoogleSignInOptions.Section)
            .Get<GoogleSignInOptions>()
            ?? new GoogleSignInOptions();
        var clientId = options.ClientId;
        var clientSecret = options.ClientSecret;
        if (string.IsNullOrWhiteSpace(clientId) && string.IsNullOrWhiteSpace(clientSecret))
            return null;

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            throw new InvalidOperationException(
                "Configuration 'Google:ClientId' and 'Google:ClientSecret' must be set together."
            );

        var authority = options.Authority;
        return new GoogleSettings(
            clientId,
            clientSecret,
            string.IsNullOrWhiteSpace(authority)
                ? GoogleSignInOptions.DefaultAuthority
                : authority.TrimEnd('/')
        );
    }
}
