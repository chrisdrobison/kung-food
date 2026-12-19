namespace KungFood.DataSources.Postgres.Admin;

// No foreign keys: an entry outlives the admin and the target it names.
public sealed class AdminAction
{
    public Guid Id { get; set; }

    public Guid AdminAccountId { get; set; }

    public string AdminEmail { get; set; } = "";

    public string Action { get; set; } = "";

    public string TargetKind { get; set; } = "";

    public Guid TargetId { get; set; }

    public string TargetName { get; set; } = "";

    public string? Details { get; set; }

    public DateTimeOffset At { get; set; }
}
