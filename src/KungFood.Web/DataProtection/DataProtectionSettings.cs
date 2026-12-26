using System.Security.Cryptography;
using System.Text;

namespace KungFood.Web.DataProtection;

/// <summary>The keys that seal the data protection keys and the households' model keys before they are kept: each derived from <c>DataProtection:KeySecret</c>, a secret of its own.</summary>
internal sealed record DataProtectionSettings(byte[] SealingKey, byte[] ModelKeySealingKey)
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
            DeriveSealingKey(secret, "kungfood-data-protection"),
            DeriveSealingKey(secret, "kungfood-household-model-keys")
        );
    }

    private static byte[] DeriveSealingKey(string secret, string purpose) =>
        HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            Encoding.UTF8.GetBytes(secret),
            32,
            info: Encoding.ASCII.GetBytes(purpose)
        );
}
