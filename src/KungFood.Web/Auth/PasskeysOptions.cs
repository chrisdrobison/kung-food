using System.ComponentModel.DataAnnotations;

namespace KungFood.Web.Auth;

/// <summary>Where the site is served from, which the passkeys people sign in with are made for.</summary>
internal sealed class PasskeysOptions
{
    public const string Section = "Passkeys";

    /// <summary>The relying party ID passkeys are made for: the site's host name, such as <c>recipes.example.com</c>, with no scheme or port.</summary>
    [Required]
    public string? ServerDomain { get; init; }

    /// <summary>The origins the browser may make and use passkeys from, such as <c>https://recipes.example.com</c>. The first is the site's public origin, from which absolute addresses such as the OAuth issuer are made.</summary>
    [Required]
    public string[] Origins { get; init; } = [];
}
