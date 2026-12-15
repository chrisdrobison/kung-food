namespace KungFood.Domain.OAuth;

/// <summary>The names under which a grant's household and permissions are kept on its authorization, since the authorization keeps no principal.</summary>
public static class OAuthGrantProperties
{
    public const string Household = "kungfood:household";
    public const string Permissions = "kungfood:permissions";
}
