namespace KungFood.DataSources.Postgres.Accounts;

public sealed class ExternalLogin
{
    public string Provider { get; set; } = "";

    public string Subject { get; set; } = "";

    public Guid AccountId { get; set; }

    public DateTimeOffset LinkedAt { get; set; }
}
