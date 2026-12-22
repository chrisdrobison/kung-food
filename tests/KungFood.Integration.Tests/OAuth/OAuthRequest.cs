using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

namespace KungFood.Integration.Tests.OAuth;

/// <summary>One client's authorization request: PKCE pair, query and token forms.</summary>
internal sealed class OAuthRequest
{
    public const string Redirect = "https://claude.ai/api/mcp/auth_callback";

    public OAuthRequest(string clientId, string origin, string redirectUri = Redirect)
    {
        ClientId = clientId;
        RedirectUri = redirectUri;
        Resource = origin + "/mcp";
        Verifier = ToBase64Url(RandomNumberGenerator.GetBytes(32));
        Challenge = ToBase64Url(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier)));
    }

    public string ClientId { get; }

    public string RedirectUri { get; }

    public string Resource { get; set; }

    public string Verifier { get; }

    public string Challenge { get; set; }

    public string? ChallengeMethod { get; set; } = "S256";

    public string? Scope { get; set; } = "offline_access";

    public string State { get; } = Guid.NewGuid().ToString("N");

    public string? ResourceInQuery { get; set; }

    public bool OmitResource { get; set; }

    public string BuildAuthorizeQuery()
    {
        var pairs = new List<(string, string?)>
        {
            ("response_type", "code"),
            ("client_id", ClientId),
            ("redirect_uri", RedirectUri),
            ("code_challenge", Challenge),
            ("code_challenge_method", ChallengeMethod),
            ("scope", Scope),
            ("state", State),
            ("resource", OmitResource ? null : ResourceInQuery ?? Resource),
        };
        return string.Join(
            "&",
            pairs
                .Where(p => p.Item2 is not null)
                .Select(p => $"{p.Item1}={Uri.EscapeDataString(p.Item2!)}")
        );
    }

    public string AuthorizePath => "/oauth/authorize?" + BuildAuthorizeQuery();

    public FormUrlEncodedContent CreateCodeExchangeForm(
        string code,
        string? resource = null,
        bool omitResource = false
    ) =>
        CreateForm(
            ("grant_type", "authorization_code"),
            ("code", code),
            ("redirect_uri", RedirectUri),
            ("client_id", ClientId),
            ("code_verifier", Verifier),
            ("resource", omitResource ? null : resource ?? Resource)
        );

    public FormUrlEncodedContent CreateRefreshForm(
        string refreshToken,
        string? resource = null,
        bool omitResource = false
    ) =>
        CreateForm(
            ("grant_type", "refresh_token"),
            ("refresh_token", refreshToken),
            ("client_id", ClientId),
            ("resource", omitResource ? null : resource ?? Resource)
        );

    private static FormUrlEncodedContent CreateForm(params (string Name, string? Value)[] fields) =>
        new(
            fields
                .Where(f => f.Value is not null)
                .Select(f => new KeyValuePair<string, string>(f.Name, f.Value!))
        );

    public static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static Uri Parse(HttpResponseMessage response) =>
        response.Headers.Location is { } location
            ? (location.IsAbsoluteUri ? location : new Uri(new Uri("http://host"), location))
            : throw new InvalidOperationException(
                $"No Location in a {(int)response.StatusCode} response."
            );

    public static string? GetParameter(Uri uri, string name) =>
        HttpUtility.ParseQueryString(uri.Query)[name];

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
