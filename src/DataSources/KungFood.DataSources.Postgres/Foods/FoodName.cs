namespace KungFood.DataSources.Postgres.Foods;

/// <summary>Another name of a food, in the order the seed gives them.</summary>
public sealed class FoodName
{
    public string FoodId { get; set; } = "";

    public int Position { get; set; }

    public string Name { get; set; } = "";
}
