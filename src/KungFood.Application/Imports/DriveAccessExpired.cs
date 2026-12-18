using FluentResults;

namespace KungFood.Application.Imports;

public sealed class DriveAccessExpired() : Error("Google Drive did not accept the access token");
