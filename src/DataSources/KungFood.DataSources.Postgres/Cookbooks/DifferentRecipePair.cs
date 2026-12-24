namespace KungFood.DataSources.Postgres.Cookbooks;

/// <summary>Two recipes a household has said are different, the lower id first.</summary>
public sealed class DifferentRecipePair
{
    public Guid HouseholdId { get; set; }

    public Guid FirstRecipeId { get; set; }

    public Guid SecondRecipeId { get; set; }
}
