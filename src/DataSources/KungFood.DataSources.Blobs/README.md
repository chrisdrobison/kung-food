# KungFood.DataSources.Blobs

What the blob store libraries share: the object key scheme, the `BlobStore` settings and the provider switch. It has no store of its own.

## References

`Domain`, `Kitchen` and `Repositories` only (`DependencyRules`). `KungFood.DataSources.S3` and `KungFood.DataSources.GoogleCloudStorage` reference it.

## Rules

1. `BlobKeys` is the one place an object key is composed from a household and a blob id (and the prefix of one household's keys, which `RemoveAllAsync` lists), and read back, so both stores keep the same keys ([ADR 0008](../../../doc/decisions/0008-s3-emulator-and-blob-keys.md)).
2. `BlobStoreOptions` binds the `BlobStore` section (`Provider`, `Bucket`). `AddKungFoodBlobs` registers it; the host reads `BlobStoreOptions.From` to choose which store library to register ([ADR 0139](../../../doc/decisions/0139-google-cloud-storage-blob-store.md)).
3. A store reads a blob into one array of its exact length: straight into it when the store sends the length first (S3), through `PooledDownloadStream` when it does not (Google Cloud Storage), never through a growing `MemoryStream`.
4. `StorageOptions` binds the `Storage` section (`HouseholdQuotaMb`); `AddKungFoodBlobs` registers the configured `StorageQuota` from it, which `StorageQuotas` in Interactors reads ([ADR 0150](../../../doc/decisions/0150-storage-quotas.md)).
