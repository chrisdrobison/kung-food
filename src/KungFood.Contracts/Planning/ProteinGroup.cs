using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A protein group of a recipe's matched ingredient lines.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ProteinGroup
{
    /// <summary>Red meat and pork.</summary>
    Meat,

    /// <summary>Chicken, turkey and other birds.</summary>
    Poultry,

    /// <summary>Fish and shellfish.</summary>
    Seafood,

    /// <summary>Beans, lentils, chickpeas and other legumes.</summary>
    Legume,

    /// <summary>Eggs.</summary>
    Egg,
}
