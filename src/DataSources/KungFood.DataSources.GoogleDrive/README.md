# KungFood.DataSources.GoogleDrive

Reads a file a member picked in Google Drive, with the member's own token, behind `IDriveFileReader` ([ADR 0125](../../../doc/decisions/0125-google-drive-import.md)).

## References

`Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`DependencyRules`).

## Rules

1. `GoogleDriveFileReader` implements `IDriveFileReader`. It is `internal sealed`, registered by `AddKungFoodGoogleDrive`, and returns a `DriveFailure` for every file it cannot get; it throws only for the caller's own cancellation.
2. The file id must match `DriveFileIds` before any call, so an id cannot change the path or the query. Redirects are not followed, so the token reaches only the configured host.
3. A Google Doc is exported as `.docx` and its name gets `.docx`; any other Google type is `NotSupported`. The byte limit is checked on the declared size, on `Content-Length` and on the bytes counted while reading. One 30-second limit covers the whole read.
4. The token is used for one read and never stored or logged; nothing here logs a request.
5. `AddKungFoodGoogleDrive` returns the Picker's settings, or null when `Google:ClientId`, `GoogleDrive:ApiKey` or `GoogleDrive:AppId` is missing; a key without an app id, or the reverse, stops the host. `GoogleDrive:ApiBase` must be https, or http on a loopback host (tests).

## Where things go

`GoogleDriveFileReader.cs` is the adapter, `GoogleDriveOptions.cs` the settings, `GoogleDriveServices.cs` the registration, `UnconfiguredDriveFiles.cs` what is registered when Drive is not set up.

## Tests

Over HTTP on the whole system against `StandInGoogleDrive`, in `./build.ps1 Test-Integration` (Docker); the settings rules in `./build.ps1 Test-Web`.
