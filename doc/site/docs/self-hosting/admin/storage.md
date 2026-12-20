---
title: Storage used
description: How storage used is counted per household, the quota a household may store, what members see on their account page, and the backfill and daily check that keep the count true.
---

# Storage used and quotas

The server keeps a ledger of every photo, imported file and uploaded archive a household stores, with its exact size. A household's storage used is the sum of its rows. Removing a photo removes its row at once, so the space is freed at once.

## What members see

**Your account** has a **Storage** section with one row, **Photos and files**, such as `212 MB of 1 GB`, or `212 MB` when the household has no limit. It is the household's total and its [quota](#quotas), rounded only for display, in units of 1024 (1 KB is 1024 bytes). A household that has stored nothing sees `0 MB of 1 GB`, or `Nothing yet` with no limit, and one at its quota sees `1 GB of 1 GB, full`.

![The Storage section of Your account](@site/screenshots/460-storage-quotas/storage-desktop.webp)

## Quotas

A household may store up to a **quota**. It has, in order, its own quota, else the default saved on the [Settings](index.md#settings) page, else `Storage:HouseholdQuotaMb` from the [configuration](../../configuration/reference.md), which starts at 1024 (1 GB). A quota is from 1 MB to 1,048,576 MB (1 TB), in whole megabytes. `0` in the configuration, and **No limit** on the Settings page and in a household's dialog, mean no limit. A household's own quota is set in [Households](households.md#a-households-own-storage-quota); the change is in force on the next upload, with no restart.

At the quota **new uploads are refused and nothing stored is removed**. A member who adds a recipe photo, imports a file (an upload or one from Google Drive) or restores an archive is told **Not enough storage left**, and nothing is stored. Removing photos frees space at once.

- A single upload is refused when the household has used all of its quota; one photo may take it a little past.
- An archive is checked before it starts: it is refused when it is larger than what is left. A restore that has started runs to the end.
- The photo of a web page being imported is left off: the recipe still drafts and saves, and the import says **There was no storage left for the page's photo.** A photo in a Paprika file is left off the same way.
- Pasted text, a page the browser sent and a recipe copied from a shared cookbook are never refused.

## The backfill

Files stored before the ledger existed have no row. The first time the server starts after an upgrade it lists the bucket and adds a row for each such file, with a kind of `Unknown` and the time the file was last changed. Running it again adds nothing, so it is safe whenever it happens. It only adds rows, and only for households that exist.

## The daily check

Once a day the server compares the bucket with the ledger, and reports:

- **Unrecorded**: a file in the bucket with no row.
- **Missing**: a row whose file is not in the bucket.

Each finding is looked at again on its own before it is reported, so a file stored or removed while the check ran is not. **The check deletes nothing and changes no row.** It only reports.

The server checks when it starts and then every hour, and runs the reconcile when none ran in the last 24 hours, so a server that restarts often still checks once a day.

A clean check logs one line at `Information`. A check with findings logs a `Warning` with the counts and bytes and the first 20 findings, each as a household id, a file id and which kind. For now the log is the place to look; the admin Overview will show the latest check later.

Each run is also kept in the `StorageChecks` table: when it ran, how many files it listed, how many rows it added, and the count and bytes of each kind of finding.
