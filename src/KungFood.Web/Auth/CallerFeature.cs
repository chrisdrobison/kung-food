using KungFood.Domain.Households;

namespace KungFood.Web.Auth;

/// <summary>The <see cref="Caller"/> the <c>HouseholdMember</c> policy resolved for this request.</summary>
internal sealed record CallerFeature(Caller Caller);
