---
title: Backups and upgrades
description: What to back up, household exports, and upgrading to a new build.
---

# Backups and upgrades

Kung Food has no built-in backup command. Back up the database, the blob store and `.env`.

The commands on this page are for Docker Compose. For Kubernetes, see [Upgrades](./helm.md#upgrades) and [Backups](./helm.md#backups) of the Helm chart.

:::caution[Restores are untested]

The commands below use each store's standard tools but haven't been tested in a full Kung Food restore. Test a restore on a spare machine before relying on it.

:::

## Database

From the directory containing `compose.yaml`, dump the whole cluster including roles:

```bash
docker compose exec -T postgres pg_dumpall -U postgres > kung-food.sql
```

Use `pg_dumpall` rather than `pg_dump` so the `kungfood_app` role is included. To restore, start only Postgres on an empty volume and load the dump:

```bash
docker compose up -d postgres
docker compose exec -T postgres psql -U postgres < kung-food.sql
```

## Blob store

The compose blob store keeps each blob as a file in the `blobs` volume, with its content type in an extended attribute. Archive the volume with `tar`, preserving extended attributes:

```bash
docker run --rm -v kung-food_blobs:/data -v "$PWD":/backup debian:stable-slim \
  tar --xattrs --xattrs-include='user.*' -czf /backup/blobs.tgz -C /data .
```

Back up the database and blobs together, ideally with the API stopped (`docker compose stop api`), so they stay consistent.

For other stores, use the provider's backup or replication.

## Household exports

Any member can export their household from **Account** → **Your data**: a zip of every recipe, version, photo and cookbook. Importing it into a household on any Kung Food server restores those. Meal plans, the shopping list, the pantry and accounts are not included, so this is not a server backup.

## Upgrades

1. Find the new tag on the [package page](https://github.com/chrisdrobison/kung-food/pkgs/container/kung-food).
2. Back up the database and the blobs.
3. Stop the API: `docker compose stop api`.
4. Set `KUNG_FOOD_TAG` to the new tag in `.env`.
5. Pull and start: `docker compose pull && docker compose up -d`.

Compose runs the new migrator before starting the new API. Migrations can't be rolled back except by restoring a backup.

There are no release notes yet; see the [roadmap](https://github.com/chrisdrobison/kung-food/blob/main/doc/plans/08-roadmap.md) and [merged pull requests](https://github.com/chrisdrobison/kung-food/pulls?q=is%3Apr+is%3Amerged).

If `compose.yaml` has changed, download it again before step 5.
