using System.Collections.Frozen;
using System.Security.Cryptography;

namespace KungFood.Web.PublicPages;

/// <summary>The two fonts the public pages are set in, served by this site.</summary>
internal static class PublicFonts
{
    public const string Body = "inter-latin-wght-normal.woff2";
    public const string Heading = "bricolage-grotesque-latin-opsz-normal.woff2";

    public static FrozenDictionary<string, byte[]> Files { get; } =
        new[] { Body, Heading }.ToFrozenDictionary(
            name => name,
            name => PublicResources.ReadBytes($"Fonts.{name}")
        );

    /// <summary>The address of a font, which changes with its bytes so it can be kept for a year.</summary>
    public static string BuildAddress(string name) =>
        $"/c/fonts/{name}?v={Convert.ToHexStringLower(SHA256.HashData(Files[name]))[..16]}";
}
