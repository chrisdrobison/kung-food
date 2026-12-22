using System.Security.Cryptography;
using KungFood.Application.OAuth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;
using Wolverine;

namespace KungFood.Web.OAuth;

/// <summary>
/// Gives the server its signing key: the one in <c>OAuth:SigningKey</c> when set, else the one kept in the database, made on first start and
/// sealed with a key derived from <c>OAuth:KeySecret</c>. The key is read once, when the server's options are first built.
/// </summary>
internal sealed class ConfigureOAuthSigningKey(IServiceScopeFactory scopes, OAuthSettings settings)
    : IConfigureOptions<OpenIddictServerOptions>
{
    public void Configure(OpenIddictServerOptions options)
    {
        using var rsa = RSA.Create();
        if (settings.SigningKeyPkcs8 is { } configured)
            rsa.ImportPkcs8PrivateKey(configured, out _);
        else
            rsa.ImportPkcs8PrivateKey(LoadOrMake(), out _);

        var key = new RsaSecurityKey(RSA.Create(rsa.ExportParameters(true)));
        key.KeyId = Convert.ToHexString(SHA256.HashData(rsa.ExportRSAPublicKey()))[..16];
        options.SigningCredentials.Add(new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
    }

    private byte[] LoadOrMake()
    {
        using var scope = scopes.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var stored = bus.InvokeAsync<StoredOAuthSigningKey>(new FindOAuthSigningKey())
            .GetAwaiter()
            .GetResult();
        if (stored.Sealed is null)
        {
            using var made = RSA.Create(3072);
            stored = bus.InvokeAsync<StoredOAuthSigningKey>(
                    new KeepOAuthSigningKey(Seal(made.ExportPkcs8PrivateKey()))
                )
                .GetAwaiter()
                .GetResult();
        }

        try
        {
            return Open(stored.Sealed!);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException(
                "The signing key kept in the database cannot be opened with 'OAuth:KeySecret'. Restore the secret it was made with, "
                    + "or delete the row of \"OAuthSigningKeys\" to make a new key, which ends every connection an assistant has made."
            );
        }
    }

    private byte[] Seal(byte[] plain)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var cipher = new byte[plain.Length];
        using var aes = new AesGcm(settings.KeyProtectionKey, 16);
        aes.Encrypt(nonce, plain, cipher, tag);
        return [.. nonce, .. tag, .. cipher];
    }

    private byte[] Open(byte[] sealedKey)
    {
        if (sealedKey.Length < 28)
            throw new CryptographicException();
        var plain = new byte[sealedKey.Length - 28];
        using var aes = new AesGcm(settings.KeyProtectionKey, 16);
        aes.Decrypt(sealedKey[..12], sealedKey[28..], sealedKey[12..28], plain);
        return plain;
    }
}
