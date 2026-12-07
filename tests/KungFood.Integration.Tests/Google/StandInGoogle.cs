using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KungFood.Integration.Tests.Google;

// A minimal OpenID Connect provider: discovery, signing keys, authorize and token endpoints. The test plays the
// person at its sign-in page by adding `as=<person id>` to the authorize URL. It checks PKCE and the client secret.
public sealed class StandInGoogle : IAsyncDisposable
{
    public const string ClientId = "kungfood-test-client";
    public const string ClientSecret = "kungfood-test-secret";

    private const string KeyId = "stand-in-key";

    private readonly RSA _key = RSA.Create(2048);
    private readonly ConcurrentDictionary<string, GooglePerson> _people = new();
    private readonly ConcurrentDictionary<string, IssuedCode> _codes = new();
    private WebApplication? _app;

    public string Authority { get; private set; } = "";

    public static async Task<StandInGoogle> StartAsync()
    {
        var google = new StandInGoogle();
        await google.StartListeningAsync();
        return google;
    }

    public GooglePerson NewPerson(bool emailVerified = true, string? email = null)
    {
        var id = Guid.NewGuid().ToString("N");
        var person = new GooglePerson(
            id,
            $"sub-{id}",
            email ?? $"alex.{id}@example.com",
            emailVerified,
            "Alex Baker"
        );
        _people[id] = person;
        return person;
    }

    // The URL a browser goes to once this person has signed in at the provider.
    public static Uri Approve(Uri authorizeUrl, GooglePerson person) =>
        new($"{authorizeUrl}&as={Uri.EscapeDataString(person.Id)}");

    private async Task StartListeningAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();

        app.MapGet("/.well-known/openid-configuration", () => Results.Json(Discovery()));
        app.MapGet("/jwks", () => Results.Json(Keys()));
        app.MapGet("/authorize", Authorize);
        app.MapPost("/token", Token);

        await app.StartAsync();
        Authority = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single()
            .TrimEnd('/');
        _app = app;
    }

    private object Discovery() =>
        new
        {
            issuer = Authority,
            authorization_endpoint = $"{Authority}/authorize",
            token_endpoint = $"{Authority}/token",
            jwks_uri = $"{Authority}/jwks",
            response_types_supported = new[] { "code" },
            subject_types_supported = new[] { "public" },
            id_token_signing_alg_values_supported = new[] { "RS256" },
            code_challenge_methods_supported = new[] { "S256" },
        };

    private object Keys()
    {
        var parameters = _key.ExportParameters(false);
        return new
        {
            keys = new[]
            {
                new
                {
                    kty = "RSA",
                    use = "sig",
                    alg = "RS256",
                    kid = KeyId,
                    n = Base64Url(parameters.Modulus!),
                    e = Base64Url(parameters.Exponent!),
                },
            },
        };
    }

    private IResult Authorize(HttpRequest request)
    {
        var query = request.Query;
        if (
            query["response_type"] != "code"
            || query["client_id"] != ClientId
            || query["code_challenge_method"] != "S256"
            || string.IsNullOrEmpty(query["code_challenge"])
            || string.IsNullOrEmpty(query["state"])
            || string.IsNullOrEmpty(query["nonce"])
            || string.IsNullOrEmpty(query["redirect_uri"])
            || !_people.TryGetValue(query["as"].ToString(), out var person)
        )
            return Results.BadRequest("The request is not one this provider will sign in.");

        var code = Base64Url(RandomNumberGenerator.GetBytes(24));
        _codes[code] = new IssuedCode(
            person,
            ClientId,
            query["redirect_uri"]!,
            query["nonce"]!,
            query["code_challenge"]!
        );
        var back =
            $"{query["redirect_uri"]}?code={code}&state={Uri.EscapeDataString(query["state"]!)}";
        return Results.Redirect(back);
    }

    private IResult Token(HttpRequest request)
    {
        var form = request.Form;
        if (form["client_secret"] != ClientSecret && !HasBasicSecret(request))
            return Error("invalid_client");

        if (
            form["grant_type"] != "authorization_code"
            || !_codes.TryRemove(form["code"].ToString(), out var issued)
            || issued.RedirectUri != form["redirect_uri"]
        )
            return Error("invalid_grant");

        var verifier = Base64Url(
            SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString()))
        );
        if (verifier != issued.CodeChallenge)
            return Error("invalid_grant");

        return Results.Json(
            new
            {
                access_token = Base64Url(RandomNumberGenerator.GetBytes(16)),
                token_type = "Bearer",
                expires_in = 3600,
                id_token = IdToken(issued),
            }
        );
    }

    private static bool HasBasicSecret(HttpRequest request) =>
        request.Headers.Authorization.ToString()
        == $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ClientId}:{ClientSecret}"))}";

    private static IResult Error(string error) =>
        Results.Json(new { error }, statusCode: StatusCodes.Status400BadRequest);

    private string IdToken(IssuedCode issued)
    {
        var now = DateTimeOffset.UtcNow;
        var header = Json(
            new
            {
                alg = "RS256",
                typ = "JWT",
                kid = KeyId,
            }
        );
        var payload = Json(
            new
            {
                iss = Authority,
                sub = issued.Person.Subject,
                aud = issued.ClientId,
                iat = now.ToUnixTimeSeconds(),
                exp = now.AddMinutes(10).ToUnixTimeSeconds(),
                nonce = issued.Nonce,
                email = issued.Person.Email,
                email_verified = issued.Person.EmailVerified,
                name = issued.Person.Name,
            }
        );
        var signed = $"{header}.{payload}";
        var signature = _key.SignData(
            Encoding.ASCII.GetBytes(signed),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        );
        return $"{signed}.{Base64Url(signature)}";
    }

    private static string Json(object value) =>
        Base64Url(JsonSerializer.SerializeToUtf8Bytes(value));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        _key.Dispose();
    }
}
