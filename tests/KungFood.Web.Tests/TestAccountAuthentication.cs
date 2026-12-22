using System.Security.Claims;
using System.Text.Encodings.Web;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace KungFood.Web.Tests;

/// <summary>
/// Signs a request in as the account its X-Test-Account header names; no header is a signed-out request. The X-Test-Signed-In-At header is
/// the time of the sign-in the session was made by, as a cookie's ticket would carry it.
/// </summary>
internal sealed class TestAccountAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Name = "TestAccount";
    public const string Header = "X-Test-Account";
    public const string SignedInAtHeader = "X-Test-Signed-In-At";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(
            Request.Headers[Header].ToString() is { Length: > 0 } account
                ? AuthenticateResult.Success(
                    new AuthenticationTicket(
                        new ClaimsPrincipal(
                            new ClaimsIdentity(
                                [new Claim(ClaimTypes.NameIdentifier, account)],
                                Name
                            )
                        ),
                        CreateSignInProperties(),
                        Name
                    )
                )
                : AuthenticateResult.NoResult()
        );

    private AuthenticationProperties CreateSignInProperties()
    {
        var properties = new AuthenticationProperties();
        if (Request.Headers[SignedInAtHeader].ToString() is { Length: > 0 } at)
            properties.Items[SessionSignInTime.Key] = at;
        return properties;
    }
}
