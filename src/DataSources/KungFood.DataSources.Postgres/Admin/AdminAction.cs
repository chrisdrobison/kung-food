namespace KungFood.DataSources.Postgres.Admin;

/// <summary>A recorded instance-admin action; has no foreign keys, so it outlives its subjects.</summary>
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
