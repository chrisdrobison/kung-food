# 0008: floci as the S3 emulator, and keys the store composes

Date: 2026-12-07. Status: accepted.

## Context

The plan chose MinIO as the local S3-compatible store. On this date MinIO's community images cannot be pulled: `minio/minio` on Docker Hub does not exist and `quay.io/minio/minio` answers 401. The only Aspire integration for it is a community package built for Aspire 13. The plan itself flagged MinIO's licence and status as unverified.

## Decision

1. The dev and test blob store is the `floci/floci:2.6.0-compat` container, declared in the AppHost as `s3`. The owner already runs it for `accidents-diy-app`, so its quirks are known. It is declared with `AddContainer`; no Aspire hosting package is added.
2. The adapter talks to it, and to real S3, Cloudflare R2 or Backblaze, through AWSSDK.S3 with `AWS__ServiceURL`. Swapping the emulator is a change to the AppHost only.
3. The bucket `blobs` is created by an init script mounted into the container, never by the API. The API's health check fails when the bucket is missing.
4. `IBlobStore` takes `Guid householdId` on every call (as [ADR 0007](0007-household-scoping.md) requires of a port) and never a key. The adapter issues the `BlobId` and composes `households/{householdId:N}/blobs/{id:N}`, so one household cannot name another's object.
5. Blobs are `byte[]` plus a content type. Streaming waits for a use case that needs files too large to buffer.
6. Emulator data is not persisted across runs, like the Postgres container. A named volume can be added when a developer needs it. (Replaced on 2026-12-21, see the addendum.)

## Consequences

1. The emulator is a young project. If it fails a contract test after an upgrade, the contract in `KungFood.Testing` shows what behaviour broke.
2. Each upload sets `UseChunkEncoding = false`, because R2 refuses chunked signing and the emulator does not, so only production would fail.
3. Another household's id reads as missing and removes as false, not as forbidden, so the store does not reveal that an id exists elsewhere (ADR 0007, item 3).
4. Added later: an interactor reaches the store only through `HouseholdFiles`, which also keeps each blob's size in a ledger; see [0137](0137-storage-ledger.md).
5. Added later: a second store, Google Cloud Storage, uses the same keys; see [0139](0139-google-cloud-storage-blob-store.md).
6. Added later: both emulators come from the floci family, each pinned in the AppHost; see [0159](0159-floci-gcp-as-the-cloud-storage-emulator.md).

## Addendum, 2026-12-21: development data is kept

Decision 6 is replaced. Postgres and the S3 emulator each have a named volume, so accounts, recipes and files are there the next time the AppHost starts.

1. **Both or neither.** A row in Postgres names its blob in the store; keeping one without the other would leave recipes whose photos are gone.
2. **The emulator runs in its `persistent` storage mode,** which writes each change to disk. Its `hybrid` mode writes later and can lose the last seconds when the container is killed. A file was read back after a kill and a new container.
3. **Tests start empty.** They run this same AppHost with `PersistData=false`, so they neither see nor change a developer's data.
4. **A volume's name comes from the AppHost's folder,** so each worktree has its own data and a branch's migrations do not touch another's.
5. **Not kept:** Mailpit's inbox, and the Cloud Storage emulator, which only the tests use.
