using OpenIddict.EntityFrameworkCore.Models;

namespace KungFood.DataSources.Postgres.OAuth;

/// <summary>What a member allowed a client: one per consent.</summary>
public sealed class OAuthGrant
    : OpenIddictEntityFrameworkCoreAuthorization<Guid, OAuthClient, OAuthToken>;
