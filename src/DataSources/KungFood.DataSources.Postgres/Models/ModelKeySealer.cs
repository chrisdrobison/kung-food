using System.Security.Cryptography;
using System.Text;
using KungFood.Domain.Models;

namespace KungFood.DataSources.Postgres.Models;

/// <summary>
/// Seals a household's model key with AES-GCM, laid out nonce, tag, cipher. The household, provider, region, address and model are
/// authenticated with it, so a sealed key moved to another household or address does not open. A service with no key seals an empty one.
/// </summary>
internal sealed class ModelKeySealer(byte[] sealingKey)
{
    private const int NonceLength = 12;
    private const int TagLength = 16;

    public static bool HoldsKey(byte[]? sealedKey) => sealedKey?.Length > NonceLength + TagLength;

    public byte[] Seal(
        string secret,
        Guid householdId,
        HouseholdModelProvider provider,
        string? region,
        string? address,
        string? model
    )
    {
        var plain = Encoding.UTF8.GetBytes(secret);
        var sealedKey = new byte[NonceLength + TagLength + plain.Length];
        RandomNumberGenerator.Fill(sealedKey.AsSpan(0, NonceLength));
        using var aes = new AesGcm(sealingKey, TagLength);
        aes.Encrypt(
            sealedKey.AsSpan(0, NonceLength),
            plain,
            sealedKey.AsSpan(NonceLength + TagLength),
            sealedKey.AsSpan(NonceLength, TagLength),
            EncodeAssociatedData(householdId, provider, region, address, model)
        );
        return sealedKey;
    }

    /// <summary>What was sealed, or null when it does not open for these values.</summary>
    public string? TryOpen(
        byte[] sealedKey,
        Guid householdId,
        HouseholdModelProvider provider,
        string? region,
        string? address,
        string? model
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
                EncodeAssociatedData(householdId, provider, region, address, model)
            );
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }

        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>
    /// Each value is written with whether it is there and its length, so no two sets of values give the same bytes. The model is written
    /// only when there is one, so keys sealed before it was kept still open.
    /// </summary>
    private static byte[] EncodeAssociatedData(
        Guid householdId,
        HouseholdModelProvider provider,
        string? region,
        string? address,
        string? model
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

        if (model is not null)
        {
            writer.Write(true);
            writer.Write(model);
        }

        writer.Flush();
        return bytes.ToArray();
    }
}
