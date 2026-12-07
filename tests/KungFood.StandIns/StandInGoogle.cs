using System.Collections.Concurrent;
using System.Net;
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

namespace KungFood.StandIns;

// A minimal OpenID Connect provider: discovery, signing keys, authorize and token endpoints. A test plays the person
// at its sign-in page by adding `as=<person id>` to the authorize URL; a browser gets a small form instead.
// It checks PKCE and the client secret.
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
        )
            return Results.BadRequest("The request is not one this provider will sign in.");

        if (!TryChoosePerson(request, out var person))
            return request.Headers.Accept.ToString().Contains("text/html")
                ? Results.Content(SignInPage(query), "text/html")
                : Results.BadRequest("The request is not one this provider will sign in.");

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

    // Either a person a test made (`as`), or one a browser typed into the form. The same email is the same Google account.
    private bool TryChoosePerson(HttpRequest request, out GooglePerson person)
    {
        var query = request.Query;
        if (_people.TryGetValue(query["as"].ToString(), out var known))
        {
            person = known;
            return true;
        }

        var email = query["email"].ToString().Trim();
        if (email.Length == 0)
        {
            person = null!;
            return false;
        }

        var hash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(email.ToLowerInvariant()))
        );
        var name = query["name"].ToString().Trim();
        person = new GooglePerson(
            hash,
            $"sub-{hash[..24]}",
            email,
            query["verified"] == "yes",
            name.Length > 0 ? name : email
        );
        _people[person.Id] = person;
        return true;
    }

    private static string SignInPage(IQueryCollection query)
    {
        var carried = string.Concat(
            query
                .Where(pair => pair.Key is not ("email" or "name" or "verified" or "as"))
                .Select(pair =>
                    $"<input type=\"hidden\" name=\"{WebUtility.HtmlEncode(pair.Key)}\" value=\"{WebUtility.HtmlEncode(pair.Value.ToString())}\">"
                )
        );
        return $"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Stand-in Google sign-in</title>
            </head>
            <body style="font-family: sans-serif; max-width: 24rem; margin: 3rem auto; padding: 0 1rem">
            <h1>Stand-in Google</h1>
            <p>A test double for Google's sign-in page. Choose who is signing in.</p>
            <form method="get" action="/authorize">
            {carried}
            <p><label>Email <input name="email" type="email" required autocomplete="off"></label></p>
            <p><label>Name <input name="name" autocomplete="off"></label></p>
            <p><label><input name="verified" type="checkbox" value="yes" checked> Google has verified this email</label></p>
            <p><button type="submit">Continue</button></p>
            </form>
            </body>
            </html>
            """;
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
