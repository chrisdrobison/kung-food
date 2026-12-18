---
title: Backups and upgrades
description: What to back up, how each member can download their own data, and how to move to a new build.
---

# Backups and upgrades

Kung Food has no backup command of its own yet. Back up its three stores: the database, the blob store and your `.env`.

:::caution[Restores are untested]

The commands below are the standard tools for each store. Nobody has yet restored a Kung Food server from them. Try a restore on a spare machine before you rely on one.

:::

## The database

Dump the whole server, roles included, from the folder with `compose.yaml`:

```bash
docker compose exec -T postgres pg_dumpall -U postgres > kung-food.sql
```

`pg_dumpall` keeps the `kungfood_app` role, which a plain `pg_dump` of the database leaves out. To restore, start only Postgres on an empty volume and feed the file back:

```bash
docker compose up -d postgres
docker compose exec -T postgres psql -U postgres < kung-food.sql
```

## The blob store

The compose file's blob store keeps each photo as a plain file in the `blobs` volume, with its content type in an extended attribute. Copy the volume with a `tar` that keeps those attributes:

```bash
docker run --rm -v kung-food_blobs:/data -v "$PWD":/backup debian:stable-slim \
  tar --xattrs --xattrs-include='user.*' -czf /backup/blobs.tgz -C /data .
```

Take the database and the blobs at the same time, ideally with the API stopped (`docker compose stop api`), so no photo is missing from one or the other.

On another store, use its own backup or replication.

## Each member's own download

Every member can download their household on **Account**, under **Your data**: a zip of every recipe, saved version, photo and cookbook. Bringing that zip into a household on any Kung Food server adds the recipes, photos and cookbooks back. It is a copy of one household's recipes, not of the server: meal plans, the shopping list, the pantry and accounts stay behind.

## Upgrades

1. Find the new tag on the [package page](https://github.com/chrisdrobison/kung-food/pkgs/container/kung-food).
2. Back up the database and the blobs.
3. Stop the API: `docker compose stop api`.
4. Set `KUNG_FOOD_TAG` to the new tag in `.env`.
5. Pull and start: `docker compose pull && docker compose up -d`.

Compose runs the new migrator before it starts the new API. A migration has no way back but your backup, so do not skip step 2.

Read the [roadmap](https://github.com/chrisdrobison/kung-food/blob/main/doc/plans/08-roadmap.md) and the recent [pull requests](https://github.com/chrisdrobison/kung-food/pulls?q=is%3Apr+is%3Amerged) for what changed; there are no release notes yet.

When `compose.yaml` itself changes, download it again before step 5.
