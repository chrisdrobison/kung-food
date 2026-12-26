---
title: Deploying without Compose
description: What Postgres, the blob store, the migrator and the API each need on a PaaS or another orchestrator.
---

# Deploying without Compose

This page lists what each component needs, for a PaaS, another orchestrator or your own scripts. On Kubernetes, use the [Helm chart](./helm.md). The [compose file](https://github.com/chrisdrobison/kung-food/blob/main/deploy/compose.yaml) is a working reference for all of it.

Settings are environment variables; see [Configuration](../configuration/index.md) for naming.

## Postgres

Postgres 18 with the `pg_trgm`, `unaccent`, `citext` and [pgvector](https://github.com/pgvector/pgvector) `vector` extensions available. The `pgvector/pgvector:pg18` image includes all of them. Older Postgres versions are untested.

Kung Food uses two roles:

| Role | Used by | Needs |
|---|---|---|
| The database owner, such as `postgres` | migrator | Permission to create extensions and roles (only tested as superuser) |
| `kungfood_app` | API | Nothing; the migrator creates it |

The migrator creates `kungfood_app` as a non-superuser with only the grants the API needs, and sets its password from [`AppRole:Password`](../configuration/reference.md#approle). The API cannot alter the schema or read migration history.

## Blob store

Any S3-compatible store. Create a private bucket before starting the API, named `blobs` unless you set [`BlobStore:Bucket`](../configuration/reference.md#blobstore). The API doesn't create it, and `/health` fails until it exists.

The API uses the AWS SDK, which reads:

| Setting | Purpose |
|---|---|
| `AWS__ServiceURL` | Store endpoint, such as `http://blobstore:7070`; omit for Amazon S3 |
| `AWS__AuthenticationRegion` | Signing region when `ServiceURL` is set, usually `us-east-1` |
| `AWS__Region` | Bucket region on Amazon S3 |
| `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` | Credentials |

Requests use path-style addressing. Only versitygw (the compose default) is tested; Amazon S3, Cloudflare R2 and Backblaze B2 are untested.

### Google Cloud Storage or Firebase Storage

Firebase Storage buckets are Cloud Storage buckets; a Firebase project's default bucket is `<project-id>.firebasestorage.app`. Create a private bucket, then:

1. Create a service account with Storage Object Admin on the bucket and download a JSON key.
2. Mount the key read-only into the API container and set `GOOGLE_APPLICATION_CREDENTIALS` to its path. On Google Cloud, the metadata server's service account is used if the variable is unset.
3. Set `BlobStore__Provider=GoogleCloudStorage` and `BlobStore__Bucket`. The `AWS…` settings are ignored.

`/health` fails if the bucket is missing or the account can't list it. Tested against an emulator only.

## Migrator

Run `kung-food-migrator` to completion before each API start, with the same tag. It needs:

- [`ConnectionStrings:kungfood`](../configuration/reference.md#connectionstrings), connecting as the database owner.
- [`AppRole:Password`](../configuration/reference.md#approle).

It applies migrations, loads the food catalogue, creates the message queue tables and enables login for `kungfood_app`. It is idempotent and exits 0.

## API

Start `kung-food` after the migrator exits 0. It listens on port 8080 as a non-root user and won't start without:

| Setting | Notes |
|---|---|
| [`ConnectionStrings:kungfood`](../configuration/reference.md#connectionstrings) | Connects as `kungfood_app` with `AppRole:Password` |
| [`Passkeys:ServerDomain`](../configuration/reference.md#passkeys) | Host name, no scheme or port |
| [`Passkeys:Origins:0`](../configuration/reference.md#passkeys) | Public origin, such as `https://recipes.example.com` |
| [`OAuth:KeySecret`](../configuration/reference.md#oauth) | At least 32 characters |
| [`DataProtection:KeySecret`](../configuration/reference.md#dataprotection) | At least 32 characters |

Behind a proxy, also set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (see [other proxies](./proxy.md#other-proxies)).

For health checks, `/health` returns 200 when the database and bucket are reachable, and `/alive` when the process is up.

Run a single API instance: SignalR uses in-memory state.

All other settings are optional; see the [configuration reference](../configuration/reference.md).

The API image includes [yt-dlp](./compose.md#youtube-videos), which reads the transcript of an imported YouTube video. If you run the API without the image, put yt-dlp on its PATH.
