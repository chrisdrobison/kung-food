using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A food of the shared catalogue that a search found.</summary>
/// <param name="Id">The food's stable id, such as `green-onion`.</param>
/// <param name="Name">The food's name.</param>
/// <param name="Category">The food's category, such as `Vegetable`.</param>
/// <param name="Aisle">The shop aisle the food is usually in, such as `Produce`.</param>
/// <param name="Exact">Whether the search text is one of the food's names.</param>
/// <param name="MatchedName">The other name the search text hit, such as `scallion`. Left out when the food's own name matched as well.</param>
public sealed record FoundFoodDetail(
    string Id,
    string Name,
    string Category,
    string Aisle,
    bool Exact,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? MatchedName = null
);
