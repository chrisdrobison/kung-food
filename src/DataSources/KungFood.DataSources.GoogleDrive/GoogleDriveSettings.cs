namespace KungFood.DataSources.GoogleDrive;

/// <summary>What the browser needs to open Google's Picker: the sign-in client, the Picker's developer key and the Cloud project number.</summary>
public sealed record GoogleDriveSettings(string ClientId, string ApiKey, string AppId);
