using System.Text.Json;

namespace KungFood.Domain.OAuth;

public static class ClientMetadataRules
{
    public const int MaxBytes = 5 * 1024;
    public const int NameMaxLength = 100;
    public const int MaxRedirectUris = 10;

    /// <summary>Reads the document served at <paramref name="clientId"/> and accepts it only if it is a public client of ours.</summary>
    public static ClientMetadataReading Read(string clientId, ReadOnlySpan<byte> body)
    {
        JsonElement root;
        try
        {
            using var parsed = JsonDocument.Parse(body.ToArray());
            root = parsed.RootElement.Clone();
        }
        catch (JsonException)
        {
            return ClientMetadataReading.Refused(ClientMetadataProblem.NotAJsonObject);
        }

        if (root.ValueKind != JsonValueKind.Object)
            return ClientMetadataReading.Refused(ClientMetadataProblem.NotAJsonObject);
        if (StringOf(root, "client_id") != clientId)
            return ClientMetadataReading.Refused(ClientMetadataProblem.ClientIdDiffers);
        if (
            root.TryGetProperty("client_secret", out _)
            || root.TryGetProperty("client_secret_expires_at", out _)
        )
            return ClientMetadataReading.Refused(ClientMetadataProblem.SecretPresent);
        if (
            root.TryGetProperty("token_endpoint_auth_method", out var method)
            && !(method.ValueKind == JsonValueKind.String && method.GetString() == "none")
        )
            return ClientMetadataReading.Refused(
                ClientMetadataProblem.AuthenticationMethodNotSupported
            );

        if (
            StringOf(root, "client_name")?.Trim() is not { Length: > 0 } name
            || name.Length > NameMaxLength
            || name.Any(char.IsControl)
        )
            return ClientMetadataReading.Refused(ClientMetadataProblem.ClientNameMissing);

        if (
            !root.TryGetProperty("redirect_uris", out var uris)
            || uris.ValueKind != JsonValueKind.Array
            || uris.GetArrayLength() == 0
        )
            return ClientMetadataReading.Refused(ClientMetadataProblem.RedirectUrisMissing);
        if (uris.GetArrayLength() > MaxRedirectUris)
            return ClientMetadataReading.Refused(ClientMetadataProblem.TooManyRedirectUris);

        var redirects = new List<string>();
        foreach (var item in uris.EnumerateArray())
        {
            var text = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
            if (RedirectUriRules.ParseRegistrableUri(text) is null)
                return ClientMetadataReading.Refused(ClientMetadataProblem.RedirectUriNotAllowed);
            redirects.Add(text!);
        }

        return ClientMetadataReading.Accepted(
            new ClientMetadataDocument(clientId, name, redirects)
        );
    }

    private static string? StringOf(JsonElement root, string member) =>
        root.TryGetProperty(member, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
