namespace KungFood.DataSources.Postgres.PublicCookbooks;

public sealed class PublicCookbookLink
{
    public Guid HouseholdId { get; set; }

    public Guid CookbookId { get; set; }

    public string Token { get; set; } = "";

    public Guid CreatedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
