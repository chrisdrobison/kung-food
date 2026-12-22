namespace KungFood.DataSources.Postgres.Admin;

/// <summary>The server's single settings row (Id 1); no row means every default.</summary>
public sealed class ServerSettings
{
    public short Id { get; set; } = 1;

    public string SignUpMode { get; set; } = ServerSettingNames.Open;

    public decimal? MonthlyModelBudgetUsd { get; set; }

    // Null is no ceiling.
    public decimal? ModelCeilingUsd { get; set; }

    // Whole megabytes; 0 is no limit, null is never saved.
    public int? HouseholdStorageQuotaMb { get; set; }
}
