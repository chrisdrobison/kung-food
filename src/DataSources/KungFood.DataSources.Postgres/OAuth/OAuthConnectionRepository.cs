using System.Text.Json;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.OAuth;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace KungFood.DataSources.Postgres.OAuth;

/// <summary>
/// A member's connections are their valid authorizations. Reading is a query on the stores; revoking goes through OpenIddict's managers,
/// so an authorization and its tokens end together and nothing it caches outlives them.
/// </summary>
internal sealed class OAuthConnectionRepository(
    KungFoodDbContext db,
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens
) : IOAuthConnectionRepository
{
    public async Task<IReadOnlyList<OAuthConnection>> ListAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    ) =>
        [
            .. (await ListValidConnectionsAsync(accountId, cancellationToken))
                .GroupBy(c => (c.ClientId, c.HouseholdId))
                .Select(g => g.OrderByDescending(c => c.CreatedAt).First())
                .OrderByDescending(c => c.CreatedAt),
        ];

    public async Task<bool> EndAsync(
        Guid accountId,
        Guid connectionId,
        CancellationToken cancellationToken = default
    )
    {
        var mine = await ListValidConnectionsAsync(accountId, cancellationToken);
        if (mine.FirstOrDefault(c => c.Id == connectionId) is not { } connection)
            return false;

        await RevokeAsync(
            mine.Where(c =>
                c.ClientId == connection.ClientId && c.HouseholdId == connection.HouseholdId
            ),
            cancellationToken
        );
        return true;
    }

    public async Task EndAllForHouseholdAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        var wanted = householdId.ToString();
        var grants = await db.Set<OAuthGrant>()
            .AsNoTracking()
            .Where(g =>
                g.Status == Statuses.Valid && g.Properties != null && g.Properties.Contains(wanted)
            )
            .Select(g => new { g.Id, g.Properties })
            .ToListAsync(cancellationToken);

        foreach (var grant in grants)
        {
            using var properties = JsonDocument.Parse(grant.Properties!);
            if (
                properties.RootElement.TryGetProperty(
                    OAuthGrantProperties.Household,
                    out var household
                )
                && household.GetString() == wanted
            )
                await RevokeAsync(grant.Id.ToString(), cancellationToken);
        }
    }

    public async Task EndAllForAccountAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    )
    {
        var subject = accountId.ToString();
        await authorizations.RevokeBySubjectAsync(subject, cancellationToken);
        await tokens.RevokeBySubjectAsync(subject, cancellationToken);
    }

    public async Task EndAllExceptAsync(
        Guid accountId,
        string clientId,
        Guid householdId,
        Guid keepId,
        CancellationToken cancellationToken = default
    ) =>
        await RevokeAsync(
            (await ListValidConnectionsAsync(accountId, cancellationToken)).Where(c =>
                c.ClientId == clientId && c.HouseholdId == householdId && c.Id != keepId
            ),
            cancellationToken
        );

    private async Task RevokeAsync(
        IEnumerable<OAuthConnection> connections,
        CancellationToken cancellationToken
    )
    {
        foreach (var connection in connections.ToList())
            await RevokeAsync(connection.Id.ToString(), cancellationToken);
    }

    private async Task RevokeAsync(string id, CancellationToken cancellationToken)
    {
        if (await authorizations.FindByIdAsync(id, cancellationToken) is { } authorization)
            await authorizations.TryRevokeAsync(authorization, cancellationToken);
        await tokens.RevokeByAuthorizationIdAsync(id, cancellationToken);
    }

    /// <summary>Lists the account's valid authorizations that name a household.</summary>
    private async Task<List<OAuthConnection>> ListValidConnectionsAsync(
        Guid accountId,
        CancellationToken cancellationToken
    )
    {
        var subject = accountId.ToString();
        var rows = await db.Set<OAuthGrant>()
            .AsNoTracking()
            .Where(g =>
                g.Subject == subject
                && g.Status == Statuses.Valid
                && g.Type == AuthorizationTypes.Permanent
            )
            .Select(g => new
            {
                g.Id,
                g.CreationDate,
                g.Properties,
                ClientId = g.Application!.ClientId,
                ClientName = g.Application.DisplayName,
            })
            .ToListAsync(cancellationToken);

        var connections = new List<OAuthConnection>();
        foreach (var row in rows)
        {
            if (row.Properties is not { Length: > 0 } json || row.ClientId is null)
                continue;
            using var properties = JsonDocument.Parse(json);
            if (
                properties.RootElement.TryGetProperty(
                    OAuthGrantProperties.Household,
                    out var household
                )
                && Guid.TryParse(household.GetString(), out var householdId)
                && properties.RootElement.TryGetProperty(
                    OAuthGrantProperties.Permissions,
                    out var held
                )
                && held.TryGetInt32(out var permissions)
            )
                connections.Add(
                    new OAuthConnection(
                        row.Id,
                        row.ClientId,
                        row.ClientName ?? "",
                        householdId,
                        (AccessTokenPermissions)permissions,
                        new DateTimeOffset(
                            DateTime.SpecifyKind(
                                row.CreationDate ?? DateTime.MinValue,
                                DateTimeKind.Utc
                            )
                        )
                    )
                );
        }
        return connections;
    }
}
