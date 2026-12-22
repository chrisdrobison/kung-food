using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Domain.AccessTokens;
using Microsoft.AspNetCore.Authorization;
using Wolverine;

namespace KungFood.Web.Auth;

/// <summary>Asks the interactor whether the token's permissions, carried on the request, include the one the tool needs.</summary>
internal sealed class McpPermissionHandler(IMessageBus bus)
    : AuthorizationHandler<McpPermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        McpPermissionRequirement requirement
    )
    {
        if (
            !int.TryParse(
                context.User.FindFirst(AccessTokenAuthenticationHandler.PermissionsClaim)?.Value,
                out var held
            )
        )
            return;

        var allowed = await bus.InvokeAsync<Result>(
            new CheckAccessTokenPermission((AccessTokenPermissions)held, requirement.Needed)
        );
        if (allowed.IsSuccess)
            context.Succeed(requirement);
        else if (allowed.HasError<AccessTokenPermissionMissing>())
            context.Fail(
                new AuthorizationFailureReason(
                    this,
                    "The access token was not given this permission."
                )
            );
    }
}
