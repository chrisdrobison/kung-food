using FluentResults;

namespace KungFood.Application.Imports;

public sealed class DriveUnavailable() : Error("Google Drive did not answer");
