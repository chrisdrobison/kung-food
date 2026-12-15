using OpenIddict.EntityFrameworkCore.Models;

namespace KungFood.DataSources.Postgres.OAuth;

/// <summary>A code, access token or refresh token. Only the hash of a token's reference is kept, and its payload is encrypted.</summary>
public sealed class OAuthToken : OpenIddictEntityFrameworkCoreToken<Guid, OAuthClient, OAuthGrant>;
