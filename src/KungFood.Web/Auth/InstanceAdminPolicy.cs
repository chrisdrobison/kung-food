namespace KungFood.Web.Auth;

/// <summary>The authorization policy for an action only an instance admin may take.</summary>
internal static class InstanceAdminPolicy
{
    public const string Name = "InstanceAdmin";
}
