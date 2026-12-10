using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>The items of one aisle.</summary>
/// <param name="Items">Unchecked items first, then checked ones, each by name.</param>
/// <param name="Aisle">The catalogue's aisle, such as `Produce`. Absent for the items the catalogue does not know.</param>
public sealed record ShoppingAisleDetail(
    IReadOnlyList<ShoppingItemDetail> Items,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Aisle = null
);
