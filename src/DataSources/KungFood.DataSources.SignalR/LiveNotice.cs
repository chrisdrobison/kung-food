namespace KungFood.DataSources.SignalR;

/// <summary>What a device is sent: which entity changed and the version it is now at. No data.</summary>
internal sealed record LiveNotice(string Entity, long Version);
