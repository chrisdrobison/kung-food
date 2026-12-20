# Storage

What a household has stored, and the checks that keep that count true. Decision: [ADR 0137](../../../doc/decisions/0137-storage-ledger.md).

## Rules

1. `HouseholdFiles` is the only type in Interactors that takes `IBlobStore` (`Only_HouseholdFiles_depends_on_the_blob_store_in_Interactors`). A handler or service that stores, reads or removes a blob takes `HouseholdFiles`, and says what a stored blob is for with a `BlobKind`.
2. Storing puts the object, then the ledger row, and removes the object again when the row fails. Removing deletes the object, then the row, even when the object was already gone.
3. `BackfillStoredBlobs`, `ReconcileStoredBlobs` and `RunStorageChecks` carry no `Caller`: the server sends them above every household. They are on the allow list in `HouseholdScopeAllowList`. They read ids and sizes, never content.
4. The reconcile deletes nothing and changes no row. Each finding is checked again on its own before it is reported.
5. What is due is `StorageCheckSchedule`, a pure rule in Domain; the handler only sends what it says.
6. The quota a household has is asked of `StorageQuotas`, nowhere else: its own (`Households.StorageQuotaMb`), else the saved server default (`ServerSettings.HouseholdStorageQuotaMb`), else the configured `StorageQuota` (`Storage:HouseholdQuotaMb`, 1024), read on every ask with no cache. In storage and configuration 0 is no limit. The rules are on `StorageQuota` in Domain ([ADR 0149](../../../doc/decisions/0149-storage-quotas.md)).
7. These paths ask the quota before they store anything, and refuse with `StorageQuotaReached` (problem `storage-quota-reached`, 409): `AddRecipePhoto` and `StartFileImport` and `StartDriveImport` when `IsReachedAsync` (used at or over the quota), and `StartArchiveRestore` when `FitsAsync` is false (the archive is larger than what is left). The restore's own photos go through `RecipePhotosHandlers.AddAsync`, which does not ask: a restore that has started runs to the end. `FetchImportImage` asks too, but does not refuse the import: the photo fails with `ImportImageFailure.StorageFull` and the recipe saves without it. These do not ask: text imports, `StartPageImport`, a page's snapshot (`FetchImport`), the children of an import, and copying a shared cookbook's recipe photo. A new path that stores a file a member sends asks the quota.

## Where things are

`StorageHandlers`, `StorageQuotas` and `HouseholdFiles`; the configured quota is the `StorageQuota` singleton that `AddKungFoodBlobs` registers from `StorageOptions` (the `Storage` section, in `KungFood.DataSources.Blobs`). `StorageChecksService` in `KungFood.Web/Hosting/` sends `RunStorageChecks` at start and every hour. `GET /api/households/{householdId}/storage` is `StorageController`; the web app's row is `features/storage/StorageSection.vue`.
