using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace KungFood.Web.Auth;

/// <summary>Answers a refused household membership as the API answers a household that does not exist, and defers every other outcome.</summary>
internal sealed class HouseholdAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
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
            authorizeResult.Forbidden
            && authorizeResult.AuthorizationFailure?.FailureReasons.Any(reason =>
                reason.Handler is HouseholdMemberHandler
            ) == true
        )
        {
            var problem = Problems.NoSuchHousehold.Refusing(Problems.NoSuchHouseholdDetail);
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
