using System.Security.Claims;
using System.Text.Encodings.Web;
using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Households;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Households;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Wolverine;

namespace KungFood.Web.Auth;

/// <summary>
/// Authenticates a request that carries <c>Authorization: Bearer &lt;access token&gt;</c> and nothing else; no cookie is read.
/// Every way of failing is the same 401 with <c>WWW-Authenticate: Bearer</c>, so a token cannot be probed.
/// </summary>
internal sealed class AccessTokenAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IMessageBus bus
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AccessToken";
    public const string PermissionsClaim = "kungfood:token-permissions";
    public const string TokenIdClaim = "kungfood:token-id";
    public const string TokenNameClaim = "kungfood:token-name";
    private const string BearerPrefix = "Bearer ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var owner = await bus.InvokeAsync<Result<AccessTokenOwner>>(
            new ResolveAccessToken(header[BearerPrefix.Length..].Trim()),
            Context.RequestAborted
        );
        var caller = owner.IsSuccess
            ? await bus.InvokeAsync<Result<Caller>>(
                new ResolveCaller(owner.Value.AccountId, owner.Value.HouseholdId),
                Context.RequestAborted
            )
            : null;
        if (caller is not { IsSuccess: true })
            return AuthenticateResult.Fail(nameof(InvalidAccessToken));

        Context.Features.Set(new CallerFeature(caller.Value));
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, caller.Value.AccountId.ToString()),
                new Claim(PermissionsClaim, ((int)owner.Value.Permissions).ToString()),
                new Claim(TokenIdClaim, owner.Value.Id.ToString()),
                new Claim(TokenNameClaim, owner.Value.Name),
            ],
            SchemeName
        );
        return AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)
        );
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }
}
