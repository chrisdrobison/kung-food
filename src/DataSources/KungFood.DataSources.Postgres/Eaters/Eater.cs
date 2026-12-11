namespace KungFood.DataSources.Postgres.Eaters;

public sealed class Eater
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public Guid? AccountId { get; set; }

    public string[] DietaryFlags { get; set; } = [];

    public List<EaterFoodExclusion> FoodExclusions { get; set; } = [];
}
