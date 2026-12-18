using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace KungFood.Web.DataProtection;

/// <summary>Seals a key element with AES-GCM before it is kept, so a read of the database alone cannot forge anything. The sealed element is <c>&lt;sealed&gt;base64&lt;/sealed&gt;</c>, laid out nonce, tag, cipher.</summary>
internal sealed class SealedXmlEncryptor(DataProtectionSettings settings) : IXmlEncryptor
{
    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        var plain = Encoding.UTF8.GetBytes(
            plaintextElement.ToString(SaveOptions.DisableFormatting)
        );
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var cipher = new byte[plain.Length];
        using var aes = new AesGcm(settings.SealingKey, 16);
        aes.Encrypt(nonce, plain, cipher, tag);
        return new EncryptedXmlInfo(
            new XElement("sealed", Convert.ToBase64String([.. nonce, .. tag, .. cipher])),
            typeof(SealedXmlDecryptor)
        );
    }
}
