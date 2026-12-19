namespace KungFood.DataSources.Postgres.Admin;

public sealed class InstanceAdmin
{
    public Guid AccountId { get; set; }

    public Guid? GrantedBy { get; set; }

    public DateTimeOffset GrantedAt { get; set; }
}
