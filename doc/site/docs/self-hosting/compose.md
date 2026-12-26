---
title: Run it with Docker Compose
description: Start Kung Food on one machine with the compose file from the repository.
---

# Run it with Docker Compose

[`deploy/compose.yaml`](https://github.com/chrisdrobison/kung-food/blob/main/deploy/compose.yaml) runs Postgres, a blob store, the migrator and the API. CI starts it with freshly built images on every change.

## 1. Download the files

```bash
mkdir kung-food && cd kung-food
curl -fsSLO https://raw.githubusercontent.com/chrisdrobison/kung-food/main/deploy/compose.yaml
curl -fsSL -o .env https://raw.githubusercontent.com/chrisdrobison/kung-food/main/deploy/.env.example
```

## 2. Fill in `.env`

Open `.env` and set:

- `KUNG_FOOD_TAG`: the newest tag from the [package page](https://github.com/chrisdrobison/kung-food/pkgs/container/kung-food).
- `KUNG_FOOD_HOST`: your domain, such as `recipes.example.com`.
- Each secret: generate with `openssl rand -hex 32`.
- Optionally, `SMTP_…` for password reset email. See [Email for password reset](../configuration/index.md#example-email-for-password-reset).

:::warning

Set the final domain before anyone signs up. Passkeys are bound to it; changing it invalidates every passkey.

Keep `.env` private and backed up. If `OAUTH_KEY_SECRET` is lost, the API won't start until you delete its signing key, which disconnects every assistant. Changing `DATA_PROTECTION_KEY_SECRET` signs everyone out, and households have to save their model keys again.

:::

## 3. Start it

```bash
docker compose up -d
```

Compose starts Postgres and the blob store, creates the `blobs` bucket, runs the migrator, then starts the API. The first start pulls images and loads the food catalogue, which takes a few minutes.

Check health:

```bash
curl http://127.0.0.1:8080/health
```

It returns `Healthy` once the database and bucket are reachable.

The API binds to `127.0.0.1:8080` only, so it isn't reachable from outside the machine until you [put it behind HTTPS](./proxy.md).

:::tip[Running locally]

Set `KUNG_FOOD_HOST=localhost` and uncomment `KUNG_FOOD_ORIGIN=http://localhost:8080`. Browsers allow passkeys on `localhost` without HTTPS.

:::

## 4. Create the first account

Open the site, choose **Create an account** and register with a passkey. The first account becomes the [instance admin](./admin/index.md) and gets its own household.

By default anyone who can reach the site can sign up, each into a separate household. To restrict this, set [`Admin:FirstAdminEmail`](./admin/index.md#who-the-first-admin-is) before the first sign-up, then switch [sign-ups](./admin/sign-ups.md) to invite only.

To add someone to your household, choose **Invite someone** on **Account**, under **Household**, and send them the link.

## 5. Optional settings

Put any other API settings in `api.env` beside `compose.yaml`, one `KEY=value` per line, using keys from the [configuration reference](../configuration/reference.md). Compose passes the file to the API if it exists. Run `docker compose up -d` after changing it.

Common additions:

- **A model provider**, for recipe extraction from photos, pantry recognition and other AI features. See [Choose a model provider](../configuration/index.md#example-choose-a-model-provider).
- **Google sign-in**. See [Google sign-in](../configuration/index.md#example-google-sign-in). The compose file already trusts `X-Forwarded-Proto`, which Google sign-in requires behind a proxy. Not yet tested with a real Google client.

## YouTube videos (optional)

With [yt-dlp](https://github.com/yt-dlp/yt-dlp) in the API container, importing a YouTube address reads the video's description and its transcript. Without it Kung Food reads only the video's description.

1. From yt-dlp's [releases page](https://github.com/yt-dlp/yt-dlp/releases/latest), download `yt-dlp_linux` (x64), or `yt-dlp_linux_aarch64` on ARM.
2. Save it beside `compose.yaml` as `yt-dlp` and make it executable:

   ```bash
   chmod 755 yt-dlp
   ```

3. Add this to the `api` service in `compose.yaml`, then run `docker compose up -d`:

   ```yaml
   volumes:
     - ./yt-dlp:/usr/local/bin/yt-dlp:ro
   ```

Replace the file when YouTube imports stop finding the transcript.

:::note

Reading videos this way may be against YouTube's terms, and YouTube may block your server's address. These steps have not been tried in the container.

:::

## Using a different blob store

The compose file uses [versitygw](https://github.com/versity/versitygw), which stores each blob as a plain file in the `blobs` volume. To use another S3-compatible store, such as Amazon S3 or Cloudflare R2:

1. Create a private bucket and a read/write key.
2. In `compose.yaml`, remove the `blobstore` and `blob-bucket` services and the API's `depends_on` entry for `blob-bucket`.
3. Replace the API's `AWS…` lines with your store's [settings](./without-compose.md#blob-store).

The API's `environment` entries in `compose.yaml` override `api.env`, so these changes go in `compose.yaml`.

### Google Cloud Storage or Firebase Storage

Create the bucket, service account and key as described in [Deploying without Compose](./without-compose.md#google-cloud-storage-or-firebase-storage), then:

1. Remove the `blobstore` and `blob-bucket` services, the API's `depends_on` entry for `blob-bucket`, and the API's `AWS…` lines.
2. Mount the key read-only into the API container, and set `GOOGLE_APPLICATION_CREDENTIALS` (the key's path in the container), `BlobStore__Provider=GoogleCloudStorage` and `BlobStore__Bucket=<your bucket>` in `api.env`.

Not yet tested against Google.
