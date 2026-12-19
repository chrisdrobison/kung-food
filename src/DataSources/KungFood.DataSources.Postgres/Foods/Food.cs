using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.DataSources.Postgres.Foods;

/// <summary>A food of the shared catalogue. Reference data: no household.</summary>
public sealed class Food
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public FoodCategory Category { get; set; }

    public FoodAisle Aisle { get; set; }

    public int? FdcId { get; set; }
    public string? Unsized { get; set; }

    public ScaleMode ScaleMode { get; set; }

    public List<FoodName> Names { get; set; } = [];

    public List<FoodPortion> Portions { get; set; } = [];
}
