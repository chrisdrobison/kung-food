using Microsoft.AspNetCore.Authorization;

namespace KungFood.Web.Auth;

/// <summary>The signed-in account is a member of the household in the route's <c>householdId</c>.</summary>
internal sealed class HouseholdMemberRequirement : IAuthorizationRequirement;
