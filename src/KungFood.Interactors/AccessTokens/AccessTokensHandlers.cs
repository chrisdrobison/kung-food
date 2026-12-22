using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Domain.AccessTokens;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.AccessTokens;

[WolverineHandler]
public static class AccessTokensHandlers
{
    public static async Task<Result<IssuedAccessToken>> Handle(
        CreateAccessToken command,
        IAccessTokenRepository tokens,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (AccessTokenRules.CleanName(command.Name) is not { } name)
            return Result.Fail<IssuedAccessToken>(new AccessTokenNameInvalid());
        if (!AccessTokenRules.IsDefined(command.Permissions))
            return Result.Fail<IssuedAccessToken>(new AccessTokenPermissionInvalid());
        if (!AccessTokenRules.IsDefined(command.Lifetime))
            return Result.Fail<IssuedAccessToken>(new AccessTokenLifetimeInvalid());

        var now = clock.GetUtcNow();
        var secret = AccessTokenRules.GenerateSecret();
        var token = new AccessToken(
            Guid.CreateVersion7(),
            command.Caller.AccountId,
            command.Caller.HouseholdId,
            name,
            now,
            null,
            command.Permissions,
            AccessTokenRules.ComputeExpiry(command.Lifetime, now)
        );
        return await tokens.AddAsync(
            command.Caller.HouseholdId,
            token,
            AccessTokenRules.HashSecret(secret)!,
            AccessTokenRules.MaxPerMember,
            cancellationToken
        )
            ? Result.Ok(new IssuedAccessToken(token, secret))
            : Result.Fail<IssuedAccessToken>(new AccessTokenLimitReached());
    }

    public static async Task<Result<IReadOnlyList<AccessToken>>> Handle(
        ListAccessTokens query,
        IAccessTokenRepository tokens,
        CancellationToken cancellationToken
    ) =>
        Result.Ok(
            await tokens.ListAsync(
                query.Caller.HouseholdId,
                query.Caller.AccountId,
                cancellationToken
            )
        );

    public static async Task<Result> Handle(
        RevokeAccessToken command,
        IAccessTokenRepository tokens,
        CancellationToken cancellationToken
    ) =>
        await tokens.RevokeAsync(
            command.Caller.HouseholdId,
            command.Caller.AccountId,
            command.TokenId,
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchAccessToken());

    public static async Task<Result<AccessTokenOwner>> Handle(
        ResolveAccessToken query,
        IAccessTokenRepository tokens,
        IHouseholdRepository households,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var now = clock.GetUtcNow();
        if (
            AccessTokenRules.HashSecret(query.Secret) is not { } hash
            || await tokens.FindOwnerBySecretHashAsync(hash, cancellationToken) is not { } owner
            || AccessTokenRules.IsExpired(owner.ExpiresAt, now)
            || !await households.IsMemberAsync(
                owner.HouseholdId,
                owner.AccountId,
                cancellationToken
            )
        )
            return Result.Fail<AccessTokenOwner>(new AccessTokenInvalid());

        await tokens.RecordUseAsync(
            owner.HouseholdId,
            owner.Id,
            now,
            AccessTokenRules.LastUsedInterval,
            cancellationToken
        );
        return Result.Ok(owner);
    }

    public static Result Handle(CheckAccessTokenPermission query) =>
        AccessTokenRules.HasPermissions(query.Held, query.Needed)
            ? Result.Ok()
            : Result.Fail(new AccessTokenPermissionMissing());
}
