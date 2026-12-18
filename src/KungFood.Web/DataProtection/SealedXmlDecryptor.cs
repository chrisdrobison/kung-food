using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace KungFood.Web.DataProtection;

/// <summary>Opens what <see cref="SealedXmlEncryptor"/> sealed. Data protection makes it, so it finds the key in the services it is given. A key that does not open is skipped and a new one made.</summary>
internal sealed class SealedXmlDecryptor(IServiceProvider services) : IXmlDecryptor
{
    public XElement Decrypt(XElement encryptedElement)
    {
        var key = services.GetRequiredService<DataProtectionSettings>().SealingKey;
        byte[] sealedKey;
        try
        {
            sealedKey = Convert.FromBase64String(encryptedElement.Value);
        }
        catch (FormatException)
        {
            throw new CryptographicException();
        }

        if (sealedKey.Length < 28)
            throw new CryptographicException();
        var plain = new byte[sealedKey.Length - 28];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(sealedKey[..12], sealedKey[28..], sealedKey[12..28], plain);
        return XElement.Parse(Encoding.UTF8.GetString(plain));
    }
}
