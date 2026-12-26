using System.Security.Cryptography;
using System.Text;
using KungFood.Domain.Models;

namespace KungFood.DataSources.Postgres.Models;

/// <summary>
/// Seals a household's model key with AES-GCM, laid out nonce, tag, cipher. The household, provider, region and address are authenticated
/// with it, so a sealed key moved to another household or address does not open.
/// </summary>
internal sealed class ModelKeySealer(byte[] sealingKey)
{
    private const int NonceLength = 12;
    private const int TagLength = 16;

    public byte[] Seal(
        ModelKeySecret secret,
        Guid householdId,
        HouseholdModelProvider provider,
        string? region,
        string? address
    )
    {
        var plain = Encoding.UTF8.GetBytes(secret.Value);
        var sealedKey = new byte[NonceLength + TagLength + plain.Length];
        RandomNumberGenerator.Fill(sealedKey.AsSpan(0, NonceLength));
        using var aes = new AesGcm(sealingKey, TagLength);
        aes.Encrypt(
            sealedKey.AsSpan(0, NonceLength),
            plain,
            sealedKey.AsSpan(NonceLength + TagLength),
            sealedKey.AsSpan(NonceLength, TagLength),
            EncodeAssociatedData(householdId, provider, region, address)
        );
        return sealedKey;
    }

    /// <summary>The key, or null when what was sealed does not open for these values.</summary>
    public ModelKeySecret? TryOpen(
        byte[] sealedKey,
        Guid householdId,
        HouseholdModelProvider provider,
        string? region,
        string? address
    )
    {
        if (sealedKey.Length < NonceLength + TagLength)
            return null;
        var plain = new byte[sealedKey.Length - NonceLength - TagLength];
        using var aes = new AesGcm(sealingKey, TagLength);
        try
        {
            aes.Decrypt(
                sealedKey.AsSpan(0, NonceLength),
                sealedKey.AsSpan(NonceLength + TagLength),
                sealedKey.AsSpan(NonceLength, TagLength),
                plain,
                EncodeAssociatedData(householdId, provider, region, address)
            );
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }

        return new ModelKeySecret(Encoding.UTF8.GetString(plain));
    }

    /// <summary>Each value is written with whether it is there and its length, so no two sets of values give the same bytes.</summary>
    private static byte[] EncodeAssociatedData(
        Guid householdId,
        HouseholdModelProvider provider,
        string? region,
        string? address
    )
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes, Encoding.UTF8);
        writer.Write(householdId.ToByteArray());
        foreach (var value in new[] { provider.ToString(), region, address })
        {
            writer.Write(value is not null);
            if (value is not null)
                writer.Write(value);
        }

        writer.Flush();
        return bytes.ToArray();
    }
}
