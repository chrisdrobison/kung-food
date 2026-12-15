using OpenIddict.EntityFrameworkCore.Models;

namespace KungFood.DataSources.Postgres.OAuth;

/// <summary>A client the authorization server knows: one per Client ID Metadata Document it has read. Not the member's data, so it has no household.</summary>
public sealed class OAuthClient
    : OpenIddictEntityFrameworkCoreApplication<Guid, OAuthGrant, OAuthToken>;
