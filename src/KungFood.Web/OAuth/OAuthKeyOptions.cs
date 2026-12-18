using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace KungFood.Web.OAuth;

/// <summary>The keys of the OAuth server that lets an assistant connect to the MCP server.</summary>
internal sealed class OAuthKeyOptions
{
    public const string Section = "OAuth";

    /// <summary>What the OAuth server derives its keys from. Changing it ends every connection an assistant has made.</summary>
    [Required]
    [PasswordPropertyText]
    [MinLength(OAuthSettings.MinimumSecretLength)]
    public string? KeySecret { get; init; }

    /// <summary>The RSA signing key, PKCS#8 in base64. With none the server makes one on first start and keeps it in the database, sealed with <c>OAuth:KeySecret</c>.</summary>
    [PasswordPropertyText]
    public string? SigningKey { get; init; }
}
