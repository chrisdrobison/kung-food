using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KungFood.Integration.Tests.Passkeys;

// A WebAuthn authenticator in software: one ES256 key pair and one discoverable credential, "none" attestation.
// It does what a browser plus platform authenticator do, so the server sees exactly what a real passkey sends.
// Limits: no counter beyond a plain increment, no other algorithms, no extensions, no attestation formats.
internal sealed class SoftwareAuthenticator
{
    private const byte UserPresent = 0x01;
    private const byte UserVerified = 0x04;
    private const byte AttestedCredentialData = 0x40;

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly byte[] _credentialId = RandomNumberGenerator.GetBytes(32);
    private byte[]? _userHandle;
    private uint _signCount;

    public string CredentialId => Base64Url(_credentialId);

    public string Register(string creationOptionsJson, string origin) =>
        Register(creationOptionsJson, origin, _ => { });

    public string Register(string creationOptionsJson, string origin, Action<JsonObject> tamper)
    {
        var options = JsonNode.Parse(creationOptionsJson)!;
        var rpId = options["rp"]!["id"]!.GetValue<string>();
        _userHandle = FromBase64Url(options["user"]!["id"]!.GetValue<string>());

        var clientData = ClientData(
            "webauthn.create",
            options["challenge"]!.GetValue<string>(),
            origin
        );
        var authData = AuthenticatorData(
            rpId,
            UserPresent | UserVerified | AttestedCredentialData,
            0,
            CredentialData()
        );

        var credential = new JsonObject
        {
            ["id"] = CredentialId,
            ["rawId"] = CredentialId,
            ["type"] = "public-key",
            ["clientExtensionResults"] = new JsonObject(),
            ["response"] = new JsonObject
            {
                ["clientDataJSON"] = Base64Url(clientData),
                ["attestationObject"] = Base64Url(AttestationObject(authData)),
                ["transports"] = new JsonArray("internal"),
            },
        };
        tamper(credential);
        return credential.ToJsonString();
    }

    public string SignIn(string requestOptionsJson, string origin) =>
        SignIn(requestOptionsJson, origin, _ => { });

    public string SignIn(string requestOptionsJson, string origin, Action<JsonObject> tamper)
    {
        var options = JsonNode.Parse(requestOptionsJson)!;
        var rpId = options["rpId"]!.GetValue<string>();

        var clientData = ClientData(
            "webauthn.get",
            options["challenge"]!.GetValue<string>(),
            origin
        );
        var authData = AuthenticatorData(rpId, UserPresent | UserVerified, ++_signCount, []);
        var signature = _key.SignData(
            [.. authData, .. SHA256.HashData(clientData)],
            HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence
        );

        var assertion = new JsonObject
        {
            ["id"] = CredentialId,
            ["rawId"] = CredentialId,
            ["type"] = "public-key",
            ["clientExtensionResults"] = new JsonObject(),
            ["response"] = new JsonObject
            {
                ["clientDataJSON"] = Base64Url(clientData),
                ["authenticatorData"] = Base64Url(authData),
                ["signature"] = Base64Url(signature),
                ["userHandle"] = _userHandle is null ? null : Base64Url(_userHandle),
            },
        };
        tamper(assertion);
        return assertion.ToJsonString();
    }

    public static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] FromBase64Url(string text)
    {
        var padded = text.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(
            padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=')
        );
    }

    private static byte[] ClientData(string type, string challenge, string origin) =>
        JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                type,
                challenge,
                origin,
                crossOrigin = false,
            }
        );

    private static byte[] AuthenticatorData(
        string rpId,
        int flags,
        uint signCount,
        byte[] credentialData
    )
    {
        var counter = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(counter, signCount);
        return
        [
            .. SHA256.HashData(Encoding.UTF8.GetBytes(rpId)),
            (byte)flags,
            .. counter,
            .. credentialData,
        ];
    }

    private byte[] CredentialData()
    {
        var length = new byte[2];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(
            length,
            (ushort)_credentialId.Length
        );
        return [.. new byte[16], .. length, .. _credentialId, .. CoseKey()];
    }

    private byte[] CoseKey()
    {
        var point = _key.ExportParameters(false).Q;
        var writer = new CborWriter(CborConformanceMode.Ctap2Canonical);
        writer.WriteStartMap(5);
        writer.WriteInt32(1);
        writer.WriteInt32(2);
        writer.WriteInt32(3);
        writer.WriteInt32(-7);
        writer.WriteInt32(-1);
        writer.WriteInt32(1);
        writer.WriteInt32(-2);
        writer.WriteByteString(point.X!);
        writer.WriteInt32(-3);
        writer.WriteByteString(point.Y!);
        writer.WriteEndMap();
        return writer.Encode();
    }

    private static byte[] AttestationObject(byte[] authData)
    {
        var writer = new CborWriter(CborConformanceMode.Ctap2Canonical);
        writer.WriteStartMap(3);
        writer.WriteTextString("fmt");
        writer.WriteTextString("none");
        writer.WriteTextString("attStmt");
        writer.WriteStartMap(0);
        writer.WriteEndMap();
        writer.WriteTextString("authData");
        writer.WriteByteString(authData);
        writer.WriteEndMap();
        return writer.Encode();
    }
}
