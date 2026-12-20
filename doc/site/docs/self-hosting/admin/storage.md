---
title: Storage used and quotas
description: Per-household storage accounting, quotas, the backfill and the daily reconciliation.
---

# Storage used and quotas

The server keeps a ledger of every photo, imported file and uploaded archive, with its exact size. A household's storage used is the sum of its entries. Deleting a file removes its entry immediately.

## Member view

**Your account** → **Storage** shows the household total and its [quota](#quotas) under **Photos and files**, such as `212 MB of 1 GB`, in binary units (1 KB = 1024 bytes). With no limit it shows `212 MB`; at the quota, `1 GB of 1 GB, full`.

![The Storage section of Your account](@site/screenshots/460-storage-quotas/storage-desktop.webp)

## Quotas

A household's quota is, in order: its own, else the default saved on the [Settings](index.md#settings) page, else `Storage:HouseholdQuotaMb` ([configuration](../../configuration/reference.md), default 1024 = 1 GB). Quotas are whole megabytes from 1 to 1,048,576 (1 TB). **No limit** in the UI, or `0` in configuration, removes the limit. Set a household's own quota from [Households](households.md#a-households-own-storage-quota). Changes apply to the next upload, with no restart.

At the quota, **new uploads are refused and nothing stored is removed**. Adding a recipe photo, importing a file (uploaded or from Google Drive) or restoring an archive fails with **Not enough storage left**. Deleting photos frees space immediately.

- A single upload is refused once the household has used its whole quota, so one photo can take it slightly over.
- An archive is checked before the restore starts and refused if it is larger than the space left. A restore that has started finishes.
- When importing from a web page, the page's photo is skipped: the recipe still saves, with **There was no storage left for the page's photo.** Photos in Paprika files are skipped the same way.
- Pasted text, pages sent by the browser and recipes copied from a shared cookbook are never refused.

## Backfill

On the first start after upgrading, the server lists the bucket and adds a ledger entry, of kind `Unknown`, for each file stored before the ledger existed. It is idempotent and only adds entries for existing households.

## Daily reconciliation

Once a day the server compares the bucket with the ledger and reports:

- **Unrecorded**: a file in the bucket with no ledger entry.
- **Missing**: a ledger entry with no file in the bucket.

Each finding is re-checked individually before being reported, to exclude files written or deleted during the run. **The check is report-only; it never deletes files or changes the ledger.**

The server checks hourly (and at startup) whether a reconciliation ran in the last 24 hours, so frequent restarts don't skip it.

A clean run logs at `Information`. A run with findings logs a `Warning` with counts, bytes and the first 20 findings (household id, file id, kind). The latest result is shown on the admin Overview's **Storage check** tile.

Each run is also stored in the `StorageChecks` table: time, files listed, entries added, and count and bytes per finding kind.
