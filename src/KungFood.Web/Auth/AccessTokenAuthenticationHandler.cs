using System.Security.Claims;
using System.Text.Encodings.Web;
using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Households;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Households;
using KungFood.Web.OAuth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Wolverine;

namespace KungFood.Web.Auth;

/// <summary>Authenticates a bearer access token, hand-made or OAuth; every failure is the same 401.</summary>
internal sealed class AccessTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IMessageBus bus,
    IOAuthAccessTokens oauth,
    OAuthSettings settings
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

        var token = header[BearerPrefix.Length..].Trim();
        var owner = await bus.InvokeAsync<Result<AccessTokenOwner>>(
            new ResolveAccessToken(token),
            Context.RequestAborted
        );
        var held = owner.IsSuccess
            ? new TokenHolder(
                owner.Value.AccountId,
                owner.Value.HouseholdId,
                (int)owner.Value.Permissions,
                owner.Value.Id,
                owner.Value.Name
            )
            : await FindOAuthHolderAsync();
        var caller = held is null
            ? null
            : await bus.InvokeAsync<Result<Caller>>(
                new ResolveCaller(held.AccountId, held.HouseholdId),
                Context.RequestAborted
            );
        if (held is null || caller is not { IsSuccess: true })
            return AuthenticateResult.Fail(nameof(AccessTokenInvalid));

        Context.Features.Set(new CallerFeature(caller.Value));
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, caller.Value.AccountId.ToString()),
                new Claim(PermissionsClaim, held.Permissions.ToString()),
                new Claim(TokenIdClaim, held.TokenId.ToString()),
                new Claim(TokenNameClaim, held.TokenName),
            ],
            SchemeName
        );
        return AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)
        );
    }

    private async Task<TokenHolder?> FindOAuthHolderAsync() =>
        await oauth.ReadAsync(Context) is { } access
            ? new TokenHolder(
                access.AccountId,
                access.HouseholdId,
                access.Permissions,
                access.AuthorizationId,
                access.ClientHost
            )
            : null;

    private sealed record TokenHolder(
        Guid AccountId,
        Guid HouseholdId,
        int Permissions,
        Guid TokenId,
        string TokenName
    );

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate =
            $"Bearer resource_metadata=\"{settings.ResourceMetadataUrl}\"";
        return Task.CompletedTask;
    }
}
