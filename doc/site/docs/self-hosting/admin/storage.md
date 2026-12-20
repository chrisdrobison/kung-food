---
title: Storage used
description: How storage used is counted per household, what members see on their account page, and the backfill and daily check that keep the count true.
---

# Storage used

The server keeps a ledger of every photo, imported file and uploaded archive a household stores, with its exact size. A household's storage used is the sum of its rows. Removing a photo removes its row at once, so the space is freed at once.

## What members see

**Your account** has a **Storage** section with one row, **Photos and files**, such as `212 MB`. It is the household's total, rounded only for display, in units of 1024 (1 KB is 1024 bytes). A household that has stored nothing sees `Nothing yet`.

![The Storage section of Your account](@site/screenshots/459-storage-used/storage-desktop.webp)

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
