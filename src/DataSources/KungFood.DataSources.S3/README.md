# KungFood.DataSources.S3

The blob store adapter over any S3-compatible service. In development it talks to the `floci` emulator the AppHost starts.

## References

`Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`DependencyRules`).

## Rules

1. `S3BlobStore` implements `IBlobStore`. Every call takes `Guid householdId`, the adapter issues the `BlobId` and composes the object key, and another household's blob reads as absent ([ADR 0008](../../../doc/decisions/0008-s3-emulator-and-blob-keys.md)).
2. The adapter is `internal sealed`. It registers itself with `AddKungFoodS3`, which also adds a `blob-store` health check.
3. It passes the shared `BlobStoreContract` against the emulator (`S3BlobStoreContract`).

## Where things go

`S3BlobStore.cs` is the adapter, `BlobStoreOptions.cs` the settings, `S3Services.cs` the registration.

## Tests

```
dotnet test --project tests/KungFood.Integration.Tests
```

It needs Docker.
