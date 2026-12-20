# 0137: A ledger of every stored blob, and storage checks over it

Date: 2026-12-19. Status: accepted.

## Context

Issue 459, slice 9 of epic 450 ([the plan](../plans/11-instance-admin.md)). A member should see how much their household has stored, and later slices set quotas and show totals to an admin. The blob store ([ADR 0008](0008-s3-emulator-and-blob-keys.md)) keeps a household's files under one prefix but cannot cheaply say how big a household's prefix is. Every handler that stored a blob called `IBlobStore` itself, so nothing could keep a count beside it.

## Decision

1. **A ledger.** `StoredBlobs` holds one row per stored blob: household, blob id, exact bytes, kind (`Photo`, `Import`, `Archive`, or `Unknown` for what the backfill found) and when it was stored. Key: household and blob id. It is household-scoped like every household table ([ADR 0065](0065-household-scoping-without-row-level-security.md)). Storage used is the sum of a household's rows, exact; rounding is for display.
2. **`HouseholdFiles` is the only way in.** An interactor service, `StoreAsync`, `ReadAsync` and `RemoveAsync`, is the only type in Interactors that takes `IBlobStore`; an architecture test keeps it so. Store puts the object, then the row, and removes the object again if the row cannot be written. Remove deletes the object, then the row, and the row goes even when the object was already gone. Read passes through, so cookbook sharing can still read another household's blob. The row is an upsert, so a backfill that listed an object just before its row was written cannot make the store fail.
3. **`IBlobInventory` lists the bucket.** Every object under `households/` as household, blob id, bytes and last modified, skipping a key that does not parse, and the size of one object or null. It reads ids and sizes, never content.
4. **Two checks, above every household.** `BackfillStoredBlobs` adds a row of kind `Unknown`, stored at the object's last-modified time, for every object that has none, and only in a household that exists; running it again adds nothing. `ReconcileStoredBlobs` lists the bucket, then reads the rows stored before the listing began, and finds objects with no row (unrecorded) and rows with no object (missing). Each finding is looked at again on its own before it is reported, so a blob stored or removed while the check ran is not. It deletes nothing and changes no row. Both save a row in `StorageChecks` (kind, when, objects listed, rows added, the counts and bytes found); a reconcile with findings logs a warning with the counts and the first 20, a clean one logs at Information. The three check messages are on the household-scope allow list, and the cross-household port methods are exempt in the same list.
5. **A schedule, in a pure rule.** `StorageCheckSchedule` says what is due from the last backfill and last reconcile: a backfill when there never was one, a reconcile when none ran in the last 24 hours. `RunStorageChecks` sends what is due. The three check handlers may run for an hour, not Wolverine's default minute. A background service in the web host sends it at start and every hour and logs and carries on when it fails, so a server restarted often still reconciles once a day and the backfill runs once, on the first start after this ships. The service is removed from the web tier's test host, which has no bucket or database.
6. **`GET /api/households/{id}/storage`** answers `{ bytes }` to a member. The account page shows one row, "Photos and files", in binary units (1 KB is 1024 bytes, as the quota of the plan is).

## Not decided here

Quotas and refusing an upload at one, the admin Households columns, the Overview's reconcile line, and deleting or repairing what a reconcile finds. A reconcile only reports, in the log for now.

## Consequences

1. A blob stored by anything but `HouseholdFiles` is never counted, since the backfill runs once; the reconcile reports it, and the architecture test makes it a failing build, not a review comment.
2. Unrecorded objects the backfill adds are counted but have no kind; a per-kind breakdown waits for a reason to want one.
3. The listing is read into memory, which a self-hosted bucket of photos can bear; a larger one would page the checks.

## Checks

The total, a removed photo's drop, the backfill, the reconcile and a failing ledger write: Integration tier on real Postgres and the emulator, through the real handlers. The listing and the size of one object: a contract run against the emulator. The schedule: Specs. `HouseholdFiles` as the only way in: Architecture. The endpoint's shape and its 404: Web. The size words and the section's states: Vitest.

Added later: see [ADR 0150](0150-storage-quotas.md).

Added later: see [ADR 0152](0152-deleting-a-household.md).
