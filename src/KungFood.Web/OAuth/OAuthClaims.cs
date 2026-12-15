namespace KungFood.Web.OAuth;

/// <summary>The claims of an OAuth grant besides <c>sub</c>, the account's id.</summary>
internal static class OAuthClaims
{
    public const string Household = "kungfood:household";
    public const string Permissions = "kungfood:permissions";
}
