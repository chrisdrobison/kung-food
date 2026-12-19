# KungFood.DataSources.S3

The blob store adapter over any S3-compatible service. In development it talks to the `floci` emulator the AppHost starts.

## References

`Blobs` (the shared keys and settings), `Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`DependencyRules`).

## Rules

1. `S3BlobStore` implements `IBlobStore`. Every call takes `Guid householdId`, the adapter issues the `BlobId` and composes the object key, and another household's blob reads as absent ([ADR 0008](../../../doc/decisions/0008-s3-emulator-and-blob-keys.md)).
2. The adapter is `internal sealed`. It registers itself with `AddKungFoodS3`, which also adds a `blob-store` health check.
3. It passes the shared `BlobStoreContract` against the emulator (`S3BlobStoreContract`).
4. `S3BlobInventory` implements `IBlobInventory`: it lists every object under `households/` as household, blob id, bytes and last modified, skipping keys that are not a household blob's, and reads the size of one object. `BlobKeys`, in `KungFood.DataSources.Blobs`, is the one place a key is composed and read back, for this adapter and the Cloud Storage one. It passes `BlobInventoryContract` (`S3BlobInventoryContract`) ([ADR 0137](../../../doc/decisions/0137-storage-ledger.md)).

## Where things go

`S3BlobStore.cs` is the adapter, `S3BlobInventory.cs` the listing, `S3Services.cs` the registration. `BlobKeys` and `BlobStoreOptions` are in `KungFood.DataSources.Blobs`; `Program.cs` picks this library when `BlobStore:Provider` is `S3`.

## Tests

```
./build.ps1 Test-Integration
```

It needs Docker.
