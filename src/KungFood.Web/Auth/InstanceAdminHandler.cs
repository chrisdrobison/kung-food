using FluentResults;
using KungFood.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Wolverine;

namespace KungFood.Web.Auth;

/// <summary>Asks the interactor whether the signed-in account is an instance admin.</summary>
internal sealed class InstanceAdminHandler(IMessageBus bus)
    : AuthorizationHandler<InstanceAdminRequirement, HttpContext>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        InstanceAdminRequirement requirement,
        HttpContext http
    )
    {
        if (
            context.User.FindAccountId() is { } accountId
            && await bus.InvokeAsync<Result<bool>>(
                new IsInstanceAdmin(accountId),
                http.RequestAborted
            )
                is { IsSuccess: true, Value: true }
        )
            context.Succeed(requirement);
        else
            context.Fail(new AuthorizationFailureReason(this, "Not an instance admin."));
    }
}
