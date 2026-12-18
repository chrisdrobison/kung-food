namespace KungFood.DataSources.Postgres.DataProtection;

/// <summary>One key of the host's data protection, as it handed it over: the key element, already sealed by the host. It belongs to no household.</summary>
public sealed class DataProtectionKey
{
    /// <summary>Data protection's friendly name for the key, such as <c>key-5c1a0a8e-...</c>.</summary>
    public string Name { get; set; } = "";

    public string Xml { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }
}
