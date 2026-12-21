# 0139: Google Cloud Storage as a second blob store

Date: 2026-12-19. Status: accepted.

## Context

Issue 476. A self-hoster on Google Cloud or Firebase should keep photos in a bucket they already have. A Firebase Storage bucket (`<project-id>.firebasestorage.app`) is a Cloud Storage bucket, so one adapter covers both. [ADR 0008](0008-s3-emulator-and-blob-keys.md) chose the S3 API and its key scheme; [ADR 0137](0137-storage-ledger.md) added the inventory port the second store must also implement.

## Decision

1. **`BlobStore:Provider`** is `S3` (the default) or `GoogleCloudStorage`; `BlobStore:Bucket` names the bucket for either. `Program.cs` registers one of the two libraries.
2. **A native adapter** over the Cloud Storage JSON API (`Google.Cloud.Storage.V1`), with Application Default Credentials: `GOOGLE_APPLICATION_CREDENTIALS` naming a service account key file, or the metadata server on Google Cloud. Google's S3-compatible XML API with HMAC keys was rejected: an HMAC key belongs to a service account and is a second kind of credential beside the one every Google workload already has, and that path could only be checked against real Google, while fake-gcs-server lets CI run the shared contracts.
3. **One key scheme.** `BlobKeys`, `BlobStoreOptions` and the provider setting live in `KungFood.DataSources.Blobs`, which both libraries reference, as `KungFood.DataSources.Models` is to the model providers. The keys stay `households/{householdId:N}/blobs/{id:N}`.
4. **The health check lists** at most one object under `households/` and never reads bucket metadata, so Storage Object Admin on the bucket is enough. It never creates the bucket. Removing a missing object returns false from the delete's 404 alone.
5. **`GoogleCloudStorage:ServiceUrl`** points the client at an emulator and sends no credentials; blank means Google.

## Consequences

1. The AppHost runs `fsouza/fake-gcs-server` as `gcs` and the integration tier runs `BlobStoreContract` and `BlobInventoryContract` against it. The API in the AppHost and `deploy/compose.yaml` stay on S3.
2. Nothing has run against a real Google bucket; an emulator can differ from Google in details the contracts do not show.
3. The two stores share keys, so a bucket-to-bucket copy should work; it is not tried or documented.

Added later: see [ADR 0152](0152-deleting-a-household.md).

Added later: `floci/floci-gcp` replaced fake-gcs-server; see [ADR 0159](0159-floci-gcp-as-the-cloud-storage-emulator.md).
