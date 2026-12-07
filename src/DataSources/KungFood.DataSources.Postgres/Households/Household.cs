namespace KungFood.DataSources.Postgres.Households;

public sealed class Household
{
    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public List<Member> Members { get; set; } = [];
}
