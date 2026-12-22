using System.Text.Json;

namespace KungFood.Domain.OAuth;

public static class ClientMetadataRules
{
    public const int MaxBytes = 5 * 1024;
    public const int NameMaxLength = 100;
    public const int MaxRedirectUris = 10;

    /// <summary>Reads the document served at <paramref name="clientId"/> and accepts it only if it is a public client of ours.</summary>
    public static ClientMetadataVerdict Read(string clientId, ReadOnlySpan<byte> body)
    {
        JsonElement root;
        try
        {
            using var parsed = JsonDocument.Parse(body.ToArray());
            root = parsed.RootElement.Clone();
        }
        catch (JsonException)
        {
            return ClientMetadataVerdict.Refused(ClientMetadataProblem.NotAJsonObject);
        }

        if (root.ValueKind != JsonValueKind.Object)
            return ClientMetadataVerdict.Refused(ClientMetadataProblem.NotAJsonObject);
        if (ReadString(root, "client_id") != clientId)
            return ClientMetadataVerdict.Refused(ClientMetadataProblem.ClientIdDiffers);
        if (
            root.TryGetProperty("client_secret", out _)
            || root.TryGetProperty("client_secret_expires_at", out _)
        )
            return ClientMetadataVerdict.Refused(ClientMetadataProblem.SecretPresent);
        if (
            root.TryGetProperty("token_endpoint_auth_method", out var method)
            && !(method.ValueKind == JsonValueKind.String && method.GetString() == "none")
        )
            return ClientMetadataVerdict.Refused(
                ClientMetadataProblem.AuthenticationMethodNotSupported
            );

        if (
            ReadString(root, "client_name")?.Trim() is not { Length: > 0 } name
            || name.Length > NameMaxLength
            || name.Any(char.IsControl)
        )
            return ClientMetadataVerdict.Refused(ClientMetadataProblem.ClientNameMissing);

        if (
            !root.TryGetProperty("redirect_uris", out var uris)
            || uris.ValueKind != JsonValueKind.Array
            || uris.GetArrayLength() == 0
        )
            return ClientMetadataVerdict.Refused(ClientMetadataProblem.RedirectUrisMissing);
        if (uris.GetArrayLength() > MaxRedirectUris)
            return ClientMetadataVerdict.Refused(ClientMetadataProblem.TooManyRedirectUris);

        var redirects = new List<string>();
        foreach (var item in uris.EnumerateArray())
        {
            var text = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            if (RedirectUriRules.ParseRegistrableUri(text) is null)
                return ClientMetadataVerdict.Refused(ClientMetadataProblem.RedirectUriNotAllowed);
            redirects.Add(text!);
        }

        return ClientMetadataVerdict.Accepted(
            new ClientMetadataDocument(clientId, name, redirects)
        );
    }

    private static string? ReadString(JsonElement root, string member) =>
        root.TryGetProperty(member, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
