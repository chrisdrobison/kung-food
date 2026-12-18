using FluentResults;

namespace KungFood.Application.Imports;

public sealed class DriveFileUnavailable()
    : Error("the file is not in the member's Google Drive, or the app may not open it");
