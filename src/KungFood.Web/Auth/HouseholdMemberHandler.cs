using FluentResults;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using Microsoft.AspNetCore.Authorization;
using Wolverine;

namespace KungFood.Web.Auth;

/// <summary>Asks the interactor whether the signed-in account belongs to the household the route names.</summary>
internal sealed class HouseholdMemberHandler(IMessageBus bus)
    : AuthorizationHandler<HouseholdMemberRequirement, HttpContext>
{
    internal const string HouseholdSuspendedReason = "The household is suspended.";

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        HouseholdMemberRequirement requirement,
        HttpContext http
    )
    {
        if (
            context.User.FindAccountId() is not { } accountId
            || http.Request.RouteValues["householdId"] is not { } route
            || !Guid.TryParse(route.ToString(), out var householdId)
        )
        {
            context.Fail(new AuthorizationFailureReason(this, "Not a member of the household."));
            return;
        }

        var resolved = await bus.InvokeAsync<Result<Caller>>(
            new ResolveCaller(accountId, householdId),
            http.RequestAborted
        );
        if (resolved.IsFailed)
        {
            context.Fail(
                new AuthorizationFailureReason(
                    this,
                    resolved.HasError<HouseholdSuspended>()
                        ? HouseholdSuspendedReason
                        : "Not a member of the household."
                )
            );
            return;
        }

        http.Features.Set(new CallerFeature(resolved.Value));
        context.Succeed(requirement);
    }
}
