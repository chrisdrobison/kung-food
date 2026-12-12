using KungFood.Domain.AccessTokens;
using Microsoft.AspNetCore.Authorization;

namespace KungFood.Web.Auth;

/// <summary>The access token on the request was given <paramref name="Needed"/> when it was made.</summary>
internal sealed record McpPermissionRequirement(AccessTokenPermissions Needed)
    : IAuthorizationRequirement;
