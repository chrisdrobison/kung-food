namespace KungFood.Web.Auth;

/// <summary>The authorization policy for <c>/mcp</c>: an access token in the <c>Authorization</c> header, and never the session cookie.</summary>
/// <remarks>The other policies here are for tools that need a permission the token was given.</remarks>
internal static class McpAccessPolicy
{
    public const string Name = "McpAccess";

    public const string ChangeShoppingList = "McpChangeShoppingList";

    public const string ChangeWeekPlan = "McpChangeWeekPlan";

    public const string ChangeRecipes = "McpChangeRecipes";

    public const string ChangeCookLog = "McpChangeCookLog";
}
