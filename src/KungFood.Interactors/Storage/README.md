# Storage

What a household has stored, and the checks that keep that count true. Decision: [ADR 0136](../../../doc/decisions/0136-storage-ledger.md).

## Rules

1. `HouseholdFiles` is the only type in Interactors that takes `IBlobStore` (`Only_HouseholdFiles_depends_on_the_blob_store_in_Interactors`). A handler or service that stores, reads or removes a blob takes `HouseholdFiles`, and says what a stored blob is for with a `BlobKind`.
2. Storing puts the object, then the ledger row, and removes the object again when the row fails. Removing deletes the object, then the row, even when the object was already gone.
3. `BackfillStoredBlobs`, `ReconcileStoredBlobs` and `RunStorageChecks` carry no `Caller`: the server sends them above every household. They are on the allow list in `HouseholdScopeAllowList`. They read ids and sizes, never content.
4. The reconcile deletes nothing and changes no row. Each finding is checked again on its own before it is reported.
5. What is due is `StorageCheckSchedule`, a pure rule in Domain; the handler only sends what it says.

## Where things are

`StorageHandlers` and `HouseholdFiles`. `StorageChecksService` in `KungFood.Web/Hosting/` sends `RunStorageChecks` at start and every hour. `GET /api/households/{householdId}/storage` is `StorageController`; the web app's row is `features/storage/StorageSection.vue`.
