namespace KungFood.Contracts;

/// <summary>A file the member picked in Google Drive, to import.</summary>
/// <param name="FileId">The file's Drive id, as the Picker gave it.</param>
/// <param name="AccessToken">The token Google gave the browser for the <c>drive.file</c> scope. It is used for this one read and never kept.</param>
public sealed record NewDriveImport(string? FileId, string? AccessToken);
