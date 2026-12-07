namespace KungFood.Web.Auth;

/// <summary>The authorization policy for an action that needs a signed-in account and no household.</summary>
internal static class SignedInPolicy
{
    public const string Name = "SignedIn";
}
