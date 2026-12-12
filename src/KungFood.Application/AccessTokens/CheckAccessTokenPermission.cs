using KungFood.Domain.AccessTokens;

namespace KungFood.Application.AccessTokens;

/// <summary>Whether a token holding <paramref name="Held"/> may do what needs <paramref name="Needed"/>.</summary>
public sealed record CheckAccessTokenPermission(
    AccessTokenPermissions Held,
    AccessTokenPermissions Needed
);
