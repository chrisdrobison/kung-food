using System.Security.Cryptography;
using System.Text;
using KungFood.Web.Hosting;

#pragma warning disable CS1591 // public only so a controller can take it; not part of the API document

namespace KungFood.Web.OAuth;

/// <summary>
/// What the authorization server needs from configuration: the public origin (the first of <c>Passkeys:Origins</c>) it is the issuer of,
/// the one resource it grants, and the secret its keys are derived from.
/// </summary>
public sealed record OAuthSettings(
    string Origin,
    string Resource,
    byte[] EncryptionKey,
    byte[] KeyProtectionKey,
    byte[]? SigningKeyPkcs8
)
{
    public const string McpPath = "/mcp";
    private const string ResourceMetadataPath = "/.well-known/oauth-protected-resource";
    public const int MinimumSecretLength = 32;

    /// <summary>The issuer both metadata documents give, character for character.</summary>
    public string Issuer => Origin + "/";

    /// <summary>Where a client finds the protected resource metadata of <c>/mcp</c>, as the 401 says.</summary>
    public string ResourceMetadataUrl => Origin + ResourceMetadataPath + McpPath;

    public static OAuthSettings From(IConfiguration configuration)
    {
        var origin = PublicOrigin.From(configuration);
        var keys = configuration.GetSection(OAuthKeyOptions.Section).Get<OAuthKeyOptions>()
            ?? new OAuthKeyOptions();
        if (keys.KeySecret is not { Length: >= MinimumSecretLength } secret)
            throw new InvalidOperationException(
                $"Configuration 'OAuth:KeySecret' is missing or shorter than {MinimumSecretLength} characters."
            );

        var bytes = Encoding.UTF8.GetBytes(secret);
        return new OAuthSettings(
            origin,
            origin + McpPath,
            HKDF.DeriveKey(
                HashAlgorithmName.SHA256,
                bytes,
                32,
                info: Encoding.ASCII.GetBytes("kungfood-oauth-encryption")
            ),
            HKDF.DeriveKey(
                HashAlgorithmName.SHA256,
                bytes,
                32,
                info: Encoding.ASCII.GetBytes("kungfood-oauth-key-protection")
            ),
            keys.SigningKey is { Length: > 0 } key ? Convert.FromBase64String(key) : null
        );
    }
}
