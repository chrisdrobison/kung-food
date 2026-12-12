using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What an access token may do. Every token can read the household's recipes, plan and shopping list; this is what more it can do. Chosen when the token is made and never changed.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AccessTokenPermission
{
    /// <summary>Reads only; changes nothing.</summary>
    ReadOnly,

    /// <summary>Reads, and adds to, checks, unchecks and removes from the shopping list.</summary>
    ChangeShoppingList,
}
