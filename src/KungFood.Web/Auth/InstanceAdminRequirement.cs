using Microsoft.AspNetCore.Authorization;

namespace KungFood.Web.Auth;

/// <summary>The signed-in account is an instance admin.</summary>
internal sealed class InstanceAdminRequirement : IAuthorizationRequirement;
