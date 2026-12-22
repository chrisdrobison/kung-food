using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Households;
using KungFood.Application.OAuth;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.OAuth;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.OAuth;

[WolverineHandler]
public static class OAuthHandlers
{
    public static async Task<Result<ClientMetadataDocument>> Handle(
        LookUpOAuthClient query,
        IClientMetadataSource clients,
        CancellationToken cancellationToken
    ) => await FetchClientDocumentAsync(query.ClientId, clients, cancellationToken);

    public static async Task<Result<OAuthConsent>> Handle(
        GetOAuthConsent query,
        IClientMetadataSource clients,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        var document = await FetchClientDocumentAsync(query.ClientId, clients, cancellationToken);
        if (document.IsFailed)
            return document.ToResult<OAuthConsent>();
        if (!RedirectUriRules.Matches(document.Value.RedirectUris, query.RedirectUri))
            return Result.Fail<OAuthConsent>(
                new OAuthClientNotAccepted("the redirect address is not listed")
            );

        var redirect = new Uri(query.RedirectUri);
        return Result.Ok(
            new OAuthConsent(
                new Uri(query.ClientId).Host,
                document.Value.ClientName,
                redirect.Host,
                RedirectUriRules.IsLoopback(redirect),
                OAuthScopes.ToPermissions(OAuthScopes.ParseRequestedScopes(query.Scope)),
                [
                    .. (
                        await households.ListForAccountAsync(query.AccountId, cancellationToken)
                    ).Select(h => new OAuthHouseholdChoice(h.Id, h.Name)),
                ]
            )
        );
    }

    public static async Task<Result<OAuthDecision>> Handle(
        DecideOAuthConsent command,
        IClientMetadataSource clients,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        if (!command.Allow)
            return Result.Ok(OAuthDecision.Denied);

        var document = await FetchClientDocumentAsync(command.ClientId, clients, cancellationToken);
        if (document.IsFailed)
            return document.ToResult<OAuthDecision>();
        if (!RedirectUriRules.Matches(document.Value.RedirectUris, command.RedirectUri))
            return Result.Fail<OAuthDecision>(
                new OAuthClientNotAccepted("the redirect address is not listed")
            );
        if (!AccessTokenRules.IsDefined(command.Permissions))
            return Result.Fail<OAuthDecision>(new AccessTokenPermissionInvalid());
        if (
            command.HouseholdId is not { } household
            || !await households.IsMemberAsync(household, command.AccountId, cancellationToken)
        )
            return Result.Fail<OAuthDecision>(new NoSuchHousehold());

        return Result.Ok(
            new OAuthDecision(
                true,
                household,
                command.Permissions,
                OAuthScopes.ListGrantedScopes(command.Permissions)
            )
        );
    }

    public static async Task<Result> Handle(
        CheckOAuthGrant query,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) =>
        await households.IsMemberAsync(query.HouseholdId, query.AccountId, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new NoSuchHousehold());

    public static async Task<Result<IReadOnlyList<OAuthConnectionWithHousehold>>> Handle(
        ListOAuthConnections query,
        IOAuthConnectionRepository connections,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        var names = (
            await households.ListForAccountAsync(query.AccountId, cancellationToken)
        ).ToDictionary(h => h.Id, h => h.Name);
        return Result.Ok<IReadOnlyList<OAuthConnectionWithHousehold>>([
            .. (await connections.ListAsync(query.AccountId, cancellationToken)).Select(
                c => new OAuthConnectionWithHousehold(c, names.GetValueOrDefault(c.HouseholdId))
            ),
        ]);
    }

    public static async Task<Result> Handle(
        EndOAuthConnection command,
        IOAuthConnectionRepository connections,
        CancellationToken cancellationToken
    ) =>
        await connections.EndAsync(command.AccountId, command.ConnectionId, cancellationToken)
            ? Result.Ok()
            : Result.Fail(new NoSuchOAuthConnection());

    public static Task Handle(
        EndEarlierOAuthConnections command,
        IOAuthConnectionRepository connections,
        CancellationToken cancellationToken
    ) =>
        connections.EndAllExceptAsync(
            command.AccountId,
            command.ClientId,
            command.HouseholdId,
            command.KeepId,
            cancellationToken
        );

    public static async Task<StoredOAuthSigningKey> Handle(
        FindOAuthSigningKey query,
        IOAuthKeyStore keys,
        CancellationToken cancellationToken
    ) => new(await keys.FindAsync(cancellationToken));

    public static async Task<StoredOAuthSigningKey> Handle(
        KeepOAuthSigningKey command,
        IOAuthKeyStore keys,
        CancellationToken cancellationToken
    ) => new(await keys.KeepAsync(command.Sealed, cancellationToken));

    private static async Task<Result<ClientMetadataDocument>> FetchClientDocumentAsync(
        string clientId,
        IClientMetadataSource clients,
        CancellationToken cancellationToken
    )
    {
        var outcome = await clients.GetAsync(clientId, cancellationToken);
        return outcome.Document is { } document
            ? Result.Ok(document)
            : Result.Fail<ClientMetadataDocument>(
                new OAuthClientNotAccepted(
                    $"{outcome.Failure} {outcome.Problem}".Trim(),
                    outcome.Failure
                )
            );
    }
}
