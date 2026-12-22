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

/// <summary>A minimal OpenID Connect provider that checks PKCE and the client secret.</summary>
public sealed class StandInGoogle : IAsyncDisposable
{
    public const string ClientId = "kungfood-test-client";
    public const string ClientSecret = "kungfood-test-secret";

    private const string KeyId = "stand-in-key";

    private readonly RSA _key = RSA.Create(2048);
    private readonly ConcurrentDictionary<string, StandInGoogleAccount> _people = new();
    private readonly ConcurrentDictionary<string, IssuedCode> _codes = new();
    private WebApplication? _app;

    public string Authority { get; private set; } = "";

    public static async Task<StandInGoogle> StartAsync()
    {
        var google = new StandInGoogle();
        await google.StartListeningAsync();
        return google;
    }

    public StandInGoogleAccount CreatePerson(bool emailVerified = true, string? email = null)
    {
        var id = Guid.NewGuid().ToString("N");
        var person = new StandInGoogleAccount(
            id,
            $"sub-{id}",
            email ?? $"alex.{id}@example.com",
            emailVerified,
            "Alex Baker"
        );
        _people[id] = person;
        return person;
    }

    /// <summary>Builds the authorize URL that signs this person in.</summary>
    public static Uri BuildSignedInUrl(Uri authorizeUrl, StandInGoogleAccount person) =>
        new($"{authorizeUrl}&as={Uri.EscapeDataString(person.Id)}");

    private async Task StartListeningAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();

        app.MapGet("/.well-known/openid-configuration", () =>
            Results.Json(BuildDiscoveryDocument())
        );
        app.MapGet("/jwks", () => Results.Json(BuildKeySet()));
        app.MapGet("/authorize", Authorize);
        app.MapPost("/token", IssueTokens);

        await app.StartAsync();
        Authority = app
            .Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses.Single()
            .TrimEnd('/');
        _app = app;
    }

    private object BuildDiscoveryDocument() =>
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

    private object BuildKeySet()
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
                    n = EncodeBase64Url(parameters.Modulus!),
                    e = EncodeBase64Url(parameters.Exponent!),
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
                ? Results.Content(BuildSignInPage(query), "text/html")
                : Results.BadRequest("The request is not one this provider will sign in.");

        var code = EncodeBase64Url(RandomNumberGenerator.GetBytes(24));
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

    /// <summary>Picks the person named by `as` or typed into the form; one email is one account.</summary>
    private bool TryChoosePerson(HttpRequest request, out StandInGoogleAccount person)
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
        person = new StandInGoogleAccount(
            hash,
            $"sub-{hash[..24]}",
            email,
            query["verified"] == "yes",
            name.Length > 0 ? name : email
        );
        _people[person.Id] = person;
        return true;
    }

    private static string BuildSignInPage(IQueryCollection query)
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

    private IResult IssueTokens(HttpRequest request)
    {
        var form = request.Form;
        if (form["client_secret"] != ClientSecret && !HasBasicSecret(request))
            return CreateErrorResult("invalid_client");

        if (
            form["grant_type"] != "authorization_code"
            || !_codes.TryRemove(form["code"].ToString(), out var issued)
            || issued.RedirectUri != form["redirect_uri"]
        )
            return CreateErrorResult("invalid_grant");

        var verifier = EncodeBase64Url(
            SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString()))
        );
        if (verifier != issued.CodeChallenge)
            return CreateErrorResult("invalid_grant");

        return Results.Json(
            new
            {
                access_token = EncodeBase64Url(RandomNumberGenerator.GetBytes(16)),
                token_type = "Bearer",
                expires_in = 3600,
                id_token = CreateIdToken(issued),
            }
        );
    }

    private static bool HasBasicSecret(HttpRequest request) =>
        request.Headers.Authorization.ToString()
        == $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ClientId}:{ClientSecret}"))}";

    private static IResult CreateErrorResult(string error) =>
        Results.Json(new { error }, statusCode: StatusCodes.Status400BadRequest);

    private string CreateIdToken(IssuedCode issued)
    {
        var now = DateTimeOffset.UtcNow;
        var header = SerializeToJson(
            new
            {
                alg = "RS256",
                typ = "JWT",
                kid = KeyId,
            }
        );
        var payload = SerializeToJson(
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
        return $"{signed}.{EncodeBase64Url(signature)}";
    }

    private static string SerializeToJson(object value) =>
        EncodeBase64Url(JsonSerializer.SerializeToUtf8Bytes(value));

    private static string EncodeBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        _key.Dispose();
    }
}
