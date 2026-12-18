using System.ComponentModel;

namespace KungFood.Web.Auth;

/// <summary>Sign-in with Google. Leave the whole section out and the site has no Google button.</summary>
internal sealed class GoogleSignInOptions
{
    public const string Section = "Google";

    public const string DefaultAuthority = "https://accounts.google.com";

    /// <summary>The client ID of the OAuth client created in Google Cloud. Set together with <c>ClientSecret</c>, or not at all.</summary>
    public string? ClientId { get; init; }

    /// <summary>The client secret of the OAuth client created in Google Cloud. Set together with <c>ClientId</c>, or not at all.</summary>
    [PasswordPropertyText]
    public string? ClientSecret { get; init; }

    /// <summary>The identity provider to sign in with. Only for pointing sign-in at a stand-in provider; leave it out to use Google.</summary>
    public string Authority { get; init; } = DefaultAuthority;
}
