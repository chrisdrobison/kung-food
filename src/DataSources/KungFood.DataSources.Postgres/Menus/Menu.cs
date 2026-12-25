namespace KungFood.DataSources.Postgres.Menus;

/// <summary>A household's menu: a name, a day and a serving time on the household's own clock, with no time zone, and how many people it is for.</summary>
public sealed class Menu
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public DateOnly Date { get; set; }

    public TimeOnly ServeTime { get; set; }

    public int? People { get; set; }
}
