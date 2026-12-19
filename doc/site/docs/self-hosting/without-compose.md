---
title: The parts, one by one
description: What Postgres, the blob store, the migrator and the API each need, for a host without Docker Compose.
---

# The parts, one by one

The compose file is one way to wire Kung Food up. On Kubernetes, a platform service or your own scripts, wire the same parts as below. The [compose file](https://github.com/chrisdrobison/kung-food/blob/main/deploy/compose.yaml) is a working example of every line here.

Settings are environment variables; [Configuration](../configuration/index.md) explains the names.

## Postgres

Postgres 18 with these extensions available: `pg_trgm`, `unaccent`, `citext` and [pgvector](https://github.com/pgvector/pgvector)'s `vector`. The `pgvector/pgvector:pg18` image has them all. Older versions have not been tried.

Kung Food uses two roles:

| Role | Used by | Needs |
|---|---|---|
| A role that owns the database, such as `postgres` | the migrator | to create extensions and roles; only the superuser has been tried |
| `kungfood_app` | the API | nothing: the migrator creates it |

The migrator creates `kungfood_app` with no superuser and no other rights, gives it only what the API needs, and sets its password from [`AppRole:Password`](../configuration/reference.md#approle). The API can never change the schema or read the migration history.

## A blob store

Any S3-compatible store. Make a private bucket before the API starts, named `blobs` unless you set [`BlobStore:Bucket`](../configuration/reference.md#blobstore). The API never makes one, and its `/health` fails while the bucket is missing.

The API reaches the store with the AWS SDK, which reads:

| Setting | For |
|---|---|
| `AWS__ServiceURL` | the store's address, such as `http://blobstore:7070`; leave it out for Amazon S3 itself |
| `AWS__AuthenticationRegion` | the signing region with a `ServiceURL`, usually `us-east-1` |
| `AWS__Region` | the bucket's region on Amazon S3 |
| `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY` | the key pair |

Requests always use path-style addresses. Only versitygw, in the compose file, has been run against the images; Amazon S3, Cloudflare R2 and Backblaze B2 have not been tried.

### Google Cloud Storage or Firebase Storage

A Firebase Storage bucket is a Cloud Storage bucket; a Firebase project's default is `<project-id>.firebasestorage.app`. Make a private bucket, then:

1. Make a service account with Storage Object Admin on that bucket, and download a JSON key for it.
2. Mount the key read-only into the API container and point `GOOGLE_APPLICATION_CREDENTIALS` at it. On Google Cloud, the metadata server's account is used when the variable is unset.
3. Set `BlobStore__Provider=GoogleCloudStorage` and `BlobStore__Bucket` to the bucket's name. The `AWS…` settings are then ignored.

The API never makes the bucket, and `/health` fails while it is missing or the account cannot list it. This has run only against an emulator, never against Google.

## The migrator

Run `kung-food-migrator` to completion before each start of the API, with the same tag. It needs:

- [`ConnectionStrings:kungfood`](../configuration/reference.md#connectionstrings), connecting as the role that owns the database.
- [`AppRole:Password`](../configuration/reference.md#approle).

It applies the migrations, loads the food catalogue, sets up the message tables and lets `kungfood_app` log in. Running it on an up-to-date database changes nothing, and it exits 0.

## The API

Start `kung-food` once the migrator has exited 0. It listens on port 8080 and runs as a non-root user. It refuses to start without:

| Setting | Notes |
|---|---|
| [`ConnectionStrings:kungfood`](../configuration/reference.md#connectionstrings) | connecting as `kungfood_app`, with the `AppRole:Password` |
| [`Passkeys:ServerDomain`](../configuration/reference.md#passkeys) | the host name, with no scheme or port |
| [`Passkeys:Origins:0`](../configuration/reference.md#passkeys) | the public origin, such as `https://recipes.example.com` |
| [`OAuth:KeySecret`](../configuration/reference.md#oauth) | a secret of at least 32 characters |
| [`DataProtection:KeySecret`](../configuration/reference.md#dataprotection) | another secret of at least 32 characters |

Behind a proxy, also set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (see [Put it behind HTTPS](./proxy.md#another-proxy)).

`/health` answers 200 when the database and the bucket both answer, and `/alive` when the process is up. Use them for your platform's checks.

Run one instance of the API: live updates are kept in memory, in one process.

Everything else is optional and listed in the [configuration reference](../configuration/reference.md).
