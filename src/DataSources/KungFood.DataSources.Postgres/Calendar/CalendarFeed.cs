namespace KungFood.DataSources.Postgres.Calendar;

public sealed class CalendarFeed
{
    public Guid HouseholdId { get; set; }

    public byte[] SecretHash { get; set; } = [];

    public DateTimeOffset TurnedOnAt { get; set; }
}
