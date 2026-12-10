namespace KungFood.DataSources.Postgres.Cookbooks;

public sealed class Cookbook
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public string NameKey { get; set; } = "";

    public string? Description { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
