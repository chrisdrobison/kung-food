namespace KungFood.DataSources.Postgres.Cookbooks;

/// <summary>A named run of a cookbook's recipes. Positions run from 0 without gaps.</summary>
public sealed class CookbookSection
{
    public Guid HouseholdId { get; set; }

    public Guid CookbookId { get; set; }

    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public string NameKey { get; set; } = "";

    public int Position { get; set; }
}
