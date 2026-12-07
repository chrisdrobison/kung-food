# KungFood.Integration.Tests

Tests that start the AppHost through `Aspire.Hosting.Testing` and use the real Postgres, the real S3 emulator, the Migrator and the API. They check the adapters and the flows that cross processes, such as signing in with a passkey over HTTP.

## References

`AppHost`, `Interactors`, both data sources and `KungFood.Testing`. It may reference a data source; Specs may not.

## Rules

1. Start infrastructure only through the AppHost, never with raw containers ([hard rule 7](../../CLAUDE.md#hard-rules)). `RunningSystem` starts it once and shares it.
2. Each port with an adapter runs the shared contract from `KungFood.Testing` against the real adapter (`S3BlobStoreContract`).
3. Behaviour that needs no infrastructure belongs in Specs.

## Where things go

A folder per slice: `Eaters/EatersOverTheApi.cs`, `Invitations/InvitationsOverTheApi.cs`, `Blobs/S3BlobStoreContract.cs`. System-level checks are at the top: `DatabaseMigration.cs`, `SystemStartup.cs`.

## Run

Docker must be running. The `web` resource runs `npm`, so install the web packages first (`npm ci` in `src/web`).

```
dotnet test --project tests/KungFood.Integration.Tests
```
