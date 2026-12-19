# KungFood.DataSources.GoogleCloudStorage

The blob store adapter over a Google Cloud Storage bucket, which a Firebase Storage bucket is. In development it talks to the `fake-gcs-server` emulator the AppHost starts.

## References

`Blobs`, `Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`DependencyRules`).

## Rules

1. `GoogleCloudStorageBlobStore` implements `IBlobStore` with the same rules as the S3 adapter: every call takes `Guid householdId`, the adapter issues the `BlobId` and composes the key, and another household's blob reads as absent ([ADR 0008](../../../doc/decisions/0008-s3-emulator-and-blob-keys.md), [ADR 0138](../../../doc/decisions/0138-google-cloud-storage-blob-store.md)).
2. The adapter is `internal sealed`. It registers itself with `AddKungFoodGoogleCloudStorage`, which also adds a `blob-store` health check that lists one object and never creates the bucket.
3. Credentials are Application Default Credentials. Only `GoogleCloudStorage:ServiceUrl` is a setting here; when it is set the client sends no credentials.
4. `GoogleCloudStorageBlobInventory` implements `IBlobInventory` as the S3 one does ([ADR 0137](../../../doc/decisions/0137-storage-ledger.md)).
5. It passes the shared `BlobStoreContract` and `BlobInventoryContract` against the emulator (`GoogleCloudStorageBlobStoreContract`, `GoogleCloudStorageBlobInventoryContract`). It has not run against Google.

## Where things go

`GoogleCloudStorageBlobStore.cs` is the adapter, `GoogleCloudStorageBlobInventory.cs` the listing, `GoogleCloudStorageOptions.cs` the settings, `GoogleCloudStorageServices.cs` the registration. `BlobKeys` and `BlobStoreOptions` are in `KungFood.DataSources.Blobs`.

## Tests

```
./build.ps1 Test-Integration
```

It needs Docker.
