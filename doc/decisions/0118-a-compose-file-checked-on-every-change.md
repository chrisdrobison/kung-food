# 0118: A compose file for self-hosters, with versitygw, started and checked on every change

Date: 2026-12-18. Status: accepted. Built by issue 420. Added later: see [ADR 0191](0191-a-helm-chart-checked-on-every-change.md) for Kubernetes.

## Context

The self-hosting guide needs a way to run the two images ([ADR 0107](0107-container-images.md)) with Postgres and a blob store. Steps and an example in a page drift from the code unnoticed: a renamed setting, a new required secret or a migrator change would break the guide and nothing would fail. The AppHost wires the system for development only, with an S3 emulator ([ADR 0008](0008-s3-emulator-and-blob-keys.md)) that keeps nothing.

MinIO, the usual self-hosted S3 store, still publishes no community image (ADR 0008).

## Decision

1. **`deploy/compose.yaml` runs Kung Food on one machine.** Postgres 18 with pgvector (`pgvector/pgvector:pg18`, as the AppHost); a blob store; a one-shot `blob-bucket` job that makes the `blobs` bucket with the AWS CLI if it is missing; the migrator as the `postgres` superuser; then the API as `kungfood_app`, on `127.0.0.1:8080` by default. Compose's `depends_on` conditions order them: the API starts only after the migrator and the bucket job exit 0.
2. **The images are named in full** (`ghcr.io/chrisdrobison/kung-food:${KUNG_FOOD_TAG}`), and the tag is required, since there is no `latest`.
3. **What a self-hoster sets is in `.env`**, described by `deploy/.env.example`: the tag, the host, an optional origin and port, and the secrets. `Passkeys:Origins:0` defaults to `https://` and the host. Any other API setting goes in an optional `deploy/api.env`, by the keys in the configuration reference ([ADR 0117](0117-configuration-reference-generated-from-settings-classes.md)), so the compose file does not list optional settings. Its `environment` lines win over `api.env`. Both files are git-ignored except the example.
4. **The blob store is versitygw** (`versity/versitygw`, pinned), on its POSIX backend: each object is a plain file in the `blobs` volume, with its metadata in extended attributes, so a backup is a copy of a folder. It is Apache-2.0, one process, and takes its root key pair from two environment variables. Garage and SeaweedFS need a layout or a config file before the first bucket; RustFS was younger.
5. **`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`** in the compose file, so behind a TLS proxy the API sees `https` and Google sign-in builds an https callback. Absolute addresses the API makes itself come from the public origin and need no headers. It is safe only while port 8080 is reachable by the proxy alone, which the loopback binding keeps.
6. **`./build.ps1 Test-Compose` checks the file.** It publishes both images from the commit to the local Docker, tags them as `ghcr.io/chrisdrobison/...:compose-check`, writes a `.env` with fresh secrets and the origin `http://localhost:18080` under `artifacts/compose-check`, runs `docker compose up --detach` under its own project name, and then requires: `/health` 200 within two minutes (the database and the bucket answer), `/` served as `text/html`, and the OAuth metadata's issuer equal to the origin. It prints the logs on failure and always runs `down --volumes`.
7. **A `Compose` job in `ci.yml` runs it** when `code` changes, and on every push to `main` ([ADR 0112](0112-ci-runs-what-a-pull-request-can-affect.md)). `deploy/` is outside `doc/` and not Markdown, so it is already `code`.

## Consequences

1. A setting that becomes required, a renamed key or a migrator that fails breaks the Compose job until the compose file follows.
2. The check proves the system starts and answers. It does not sign in, upload a photo or pass through a proxy; those steps of the guide are unverified until someone runs them.
3. The published images are built for `linux/amd64` only, so the compose file runs on ARM hosts only under emulation. The check runs on the machine's own architecture.
4. The check builds images, so the Compose job takes minutes, beside the other jobs.
5. versitygw keeps metadata in extended attributes: a backup that drops them loses each photo's content type. The guide's backup command keeps them.
6. Both packages were made public on ghcr.io (an anonymous pull of `2026.12.18.1` worked on 2026-12-18), so a host pulls with no login.
