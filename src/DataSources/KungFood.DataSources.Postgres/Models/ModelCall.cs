using KungFood.Domain.Models;

namespace KungFood.DataSources.Postgres.Models;

public sealed class ModelCall
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public ModelCapability Capability { get; set; }

    public string Model { get; set; } = "";

    public long InputTokens { get; set; }

    public long OutputTokens { get; set; }

    public decimal CostUsd { get; set; }

    public DateTimeOffset At { get; set; }

    public Guid CalledBy { get; set; }
}
