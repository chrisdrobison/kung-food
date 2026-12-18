using System.Security.Cryptography;
using System.Text;

namespace KungFood.Web.DataProtection;

/// <summary>The key that seals the data protection keys before they are kept: derived from <c>DataProtection:KeySecret</c>, a secret of its own.</summary>
internal sealed record DataProtectionSettings(byte[] SealingKey)
{
    public const int MinimumSecretLength = 32;

    public static DataProtectionSettings From(IConfiguration configuration)
    {
        if (
            configuration
                .GetSection(DataProtectionKeyOptions.Section)
                .Get<DataProtectionKeyOptions>()
                ?.KeySecret
            is not { Length: >= MinimumSecretLength } secret
        )
            throw new InvalidOperationException(
                $"Configuration 'DataProtection:KeySecret' is missing or shorter than {MinimumSecretLength} characters."
            );

        return new DataProtectionSettings(
            HKDF.DeriveKey(
                HashAlgorithmName.SHA256,
                Encoding.UTF8.GetBytes(secret),
                32,
                info: Encoding.ASCII.GetBytes("kungfood-data-protection")
            )
        );
    }
}
