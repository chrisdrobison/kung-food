using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace KungFood.Web.Auth;

/// <summary>Answers a refused household membership as the API answers a household that does not exist, a refused instance admin as the API answers a path it does not have, and defers every other outcome.</summary>
internal sealed class RefusalAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler fallback = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult
    )
    {
        if (
            (authorizeResult.Forbidden || authorizeResult.Challenged)
            && policy.Requirements.OfType<InstanceAdminRequirement>().Any()
        )
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (
            authorizeResult.Forbidden
            && authorizeResult.AuthorizationFailure?.FailureReasons.Any(reason =>
                reason.Handler is HouseholdMemberHandler
            ) == true
        )
        {
            var suspended = authorizeResult.AuthorizationFailure.FailureReasons.Any(reason =>
                reason.Message == HouseholdMemberHandler.HouseholdSuspendedReason
            );
            var problem = suspended
                ? Problems.HouseholdSuspended.CreateProblemDetails(
                    "An admin of this server has suspended the household. Your other households work as before."
                )
                : Problems.NoSuchHousehold.CreateProblemDetails(Problems.NoSuchHouseholdDetail);
            problem.Instance = context.Request.Path;
            context.Response.StatusCode = problem.Status!.Value;
            await context.Response.WriteAsJsonAsync(
                problem,
                options: null,
                contentType: Problems.ContentType
            );
            return;
        }

        await fallback.HandleAsync(next, context, policy, authorizeResult);
    }
}
