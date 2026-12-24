using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>The things to buy of one aisle.</summary>
/// <param name="Things">By name.</param>
/// <param name="Aisle">The catalogue's aisle, such as `Produce`. Absent for the things the catalogue does not know.</param>
public sealed record ThingsToBuyDetail(
    IReadOnlyList<ThingToBuyDetail> Things,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Aisle = null
);
