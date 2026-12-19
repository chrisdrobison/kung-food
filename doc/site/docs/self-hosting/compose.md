---
title: Run it with Docker Compose
description: Start Kung Food on one machine with the compose file from the repository.
---

# Run it with Docker Compose

The repository ships [`deploy/compose.yaml`](https://github.com/chrisdrobison/kung-food/blob/main/deploy/compose.yaml). It starts Postgres, a blob store, the migrator and the API. Every change to Kung Food starts it with freshly built images and checks that the API answers, so it stays in step with the code.

## 1. Get the files

On the server, make a folder and download two files into it:

```bash
mkdir kung-food && cd kung-food
curl -fsSLO https://raw.githubusercontent.com/chrisdrobison/kung-food/main/deploy/compose.yaml
curl -fsSL -o .env https://raw.githubusercontent.com/chrisdrobison/kung-food/main/deploy/.env.example
```

## 2. Fill in `.env`

Open `.env` and set:

- `KUNG_FOOD_TAG` to the newest tag from the [package page](https://github.com/chrisdrobison/kung-food/pkgs/container/kung-food).
- `KUNG_FOOD_HOST` to your domain, such as `recipes.example.com`.
- Every secret, each made with `openssl rand -hex 32`.
- Optionally the `SMTP_…` lines, so people can reset a forgotten password by email. See [Email for password reset](../configuration/index.md#example-email-for-password-reset).

Choose the domain before anyone signs up. Passkeys are made for it, and a new domain means new passkeys for everyone.

Keep `.env` private and backed up. Without its `OAUTH_KEY_SECRET` the API will not start until you delete its signing key, which ends every assistant's connection. A new `DATA_PROTECTION_KEY_SECRET` signs everyone out.

## 3. Start it

```bash
docker compose up -d
```

Compose starts Postgres and the blob store, makes the `blobs` bucket, runs the migrator, and then starts the API. The first start downloads the images and loads the food catalogue, so give it a few minutes.

Check that it is healthy:

```bash
curl http://127.0.0.1:8080/health
```

It answers `Healthy` once the database and the bucket both answer.

The API listens on `127.0.0.1:8080` only. Nothing outside the machine reaches it until you [put it behind HTTPS](./proxy.md).

:::tip[Try it on your own computer first]

Set `KUNG_FOOD_HOST=localhost` and uncomment `KUNG_FOOD_ORIGIN=http://localhost:8080`, then open that address. Browsers allow passkeys on `localhost` without HTTPS.

:::

## 4. Sign in for the first time

Open your site and choose **Create an account**. Enter your email and name, then **Create account with a passkey**. Your account starts a household of its own.

Two things to know:

- **Anyone who reaches the site can create an account.** Each gets a separate household and sees nothing of yours. There is no setting to close sign-up yet.
- **To add someone to your household, send them a link.** On **Account**, choose **Invite someone**. They open the link, sign in or create an account, and choose **Join**. A new account starts a household of its own too, so they can switch between the two on **Account**.

## 5. Optional settings

Anything else the API reads goes in a file named `api.env` beside `compose.yaml`, one `KEY=value` per line, with the keys from the [configuration reference](../configuration/reference.md). Compose passes it to the API if it exists. Run `docker compose up -d` again after changing it.

The two settings most people add:

- **A model provider**, for reading recipes from photos, naming foods on a pantry shelf and other model features. See [Choose a model provider](../configuration/index.md#example-choose-a-model-provider).
- **Google sign-in**, beside passkeys. See [Google sign-in](../configuration/index.md#example-google-sign-in). The compose file already trusts the proxy's `X-Forwarded-Proto` header, which Google sign-in needs behind a proxy; this has not been tried with a real Google client yet.

## Swapping the blob store

The compose file uses [versitygw](https://github.com/versity/versitygw), which keeps each photo as a plain file in the `blobs` volume. To use another S3-compatible store, such as Amazon S3 or Cloudflare R2:

1. Make a private bucket there, and a key that can read and write it.
2. In `compose.yaml`, remove the `blobstore` and `blob-bucket` services and the API's `depends_on` entry for `blob-bucket`.
3. Replace the API's `AWS…` lines with your store's settings, which [The parts, one by one](./without-compose.md#a-blob-store) lists.

The API's own lines win over `api.env`, so these go in `compose.yaml`.

### Google Cloud Storage or Firebase Storage

Make the bucket, the service account and its key as [The parts, one by one](./without-compose.md#google-cloud-storage-or-firebase-storage) describes, then:

1. Remove the `blobstore` and `blob-bucket` services and the API's `depends_on` entry for `blob-bucket`, and the API's `AWS…` lines.
2. Mount the key into the API container read-only, and put `GOOGLE_APPLICATION_CREDENTIALS` (the key's path in the container), `BlobStore__Provider=GoogleCloudStorage` and `BlobStore__Bucket=<your bucket>` in `api.env`.

This has not been run against Google.
