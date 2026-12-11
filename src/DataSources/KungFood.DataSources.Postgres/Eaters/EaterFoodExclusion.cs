namespace KungFood.DataSources.Postgres.Eaters;

/// <summary>A catalogue food an eater does not eat. The food is not a foreign key: the catalogue is reference data the migrator may change.</summary>
public sealed class EaterFoodExclusion
{
    public Guid HouseholdId { get; set; }

    public Guid EaterId { get; set; }

    public string FoodId { get; set; } = "";

    public Domain.Eaters.FoodExclusionKind Kind { get; set; }
}
