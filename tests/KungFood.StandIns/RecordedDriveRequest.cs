namespace KungFood.StandIns;

/// <param name="Path">The path and query as the server sent them.</param>
/// <param name="Authorization">The <c>Authorization</c> header, or an empty string.</param>
public sealed record RecordedDriveRequest(string Path, string Authorization);
