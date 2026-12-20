---
title: Storage used
description: Per-household storage accounting, the backfill and the daily reconciliation.
---

# Storage used

The server keeps a ledger of every photo, imported file and uploaded archive, with its exact size. A household's storage used is the sum of its entries. Deleting a file removes its entry immediately.

## Member view

**Your account** → **Storage** shows the household total under **Photos and files**, such as `212 MB`, in binary units (1 KB = 1024 bytes).

![The Storage section of Your account](@site/screenshots/459-storage-used/storage-desktop.webp)

## Backfill

On the first start after upgrading, the server lists the bucket and adds a ledger entry, of kind `Unknown`, for each file stored before the ledger existed. It is idempotent and only adds entries for existing households.

## Daily reconciliation

Once a day the server compares the bucket with the ledger and reports:

- **Unrecorded**: a file in the bucket with no ledger entry.
- **Missing**: a ledger entry with no file in the bucket.

Each finding is re-checked individually before being reported, to exclude files written or deleted during the run. **The check is report-only; it never deletes files or changes the ledger.**

The server checks hourly (and at startup) whether a reconciliation ran in the last 24 hours, so frequent restarts don't skip it.

A clean run logs at `Information`. A run with findings logs a `Warning` with counts, bytes and the first 20 findings (household id, file id, kind). Results aren't shown in the admin UI yet.

Each run is also stored in the `StorageChecks` table: time, files listed, entries added, and count and bytes per finding kind.
