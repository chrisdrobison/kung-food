namespace KungFood.Web.Auth;

internal static class GoogleSignIn
{
    /// <summary>The authentication scheme of the OpenID Connect handler.</summary>
    public const string Scheme = "Google";

    /// <summary>The name the account's login is stored under.</summary>
    public const string Provider = "google";

    /// <summary>The challenge property that asks Google's account chooser with this email as the hint.</summary>
    public const string LoginHintItem = ".kf.loginHint";

    public const string CallbackPath = "/api/auth/google/callback";
}
