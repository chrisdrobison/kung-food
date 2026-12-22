using KungFood.Domain.Households;

namespace KungFood.Web.Auth;

internal static class HttpContextCallerExtensions
{
    /// <summary>The caller the <c>HouseholdMember</c> policy resolved. Only an action carrying that policy has one.</summary>
    public static Caller GetCaller(this HttpContext context) =>
        context.Features.Get<CallerFeature>()?.Caller
        ?? throw new InvalidOperationException(
            $"No caller: the action needs [Authorize(Policy = \"{HouseholdMemberPolicy.Name}\")]."
        );
}
