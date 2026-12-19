namespace KungFood.Contracts;

/// <summary>What the browser needs to open Google's Picker. All three are public values.</summary>
/// <param name="ClientId">The Google OAuth client the browser asks a <c>drive.file</c> token with: the sign-in client.</param>
/// <param name="ApiKey">The Picker's developer key.</param>
/// <param name="AppId">The Google Cloud project number.</param>
public sealed record DrivePickerSettings(string ClientId, string ApiKey, string AppId);
