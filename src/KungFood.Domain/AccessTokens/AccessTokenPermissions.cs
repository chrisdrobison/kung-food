namespace KungFood.Domain.AccessTokens;

/// <summary>What a token may do beyond reading, chosen when it is made and never changed. Every token can read; a new permission is a new flag.</summary>
[Flags]
public enum AccessTokenPermissions
{
    ReadOnly = 0,
    ChangeShoppingList = 1,
    ChangeWeekPlan = 2,
    ChangeRecipes = 4,
    ChangeCookLog = 8,
}
