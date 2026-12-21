# 0159: floci-gcp as the Cloud Storage emulator

Date: 2026-12-21. Status: accepted.

## Context

[ADR 0139](0139-google-cloud-storage-blob-store.md) checks the Cloud Storage adapter against `fsouza/fake-gcs-server`. That emulator drops trailing zeros from a timestamp's fraction (`15:26:14.46141Z`), which `Google.Cloud.Storage.V1` refuses, so the adapter parsed the time itself for the emulator's sake. The S3 emulator is already floci ([ADR 0008](0008-s3-emulator-and-blob-keys.md)), whose family has a separate Google Cloud image.

## Decision

1. The AppHost's `gcs` container is `floci/floci-gcp`, pinned to a release. Only the integration tier's blob contracts use it; the API stays on S3.
2. An init script, `gcs/create-buckets.sh`, makes the `blobs` bucket, as `s3/create-buckets.sh` does for S3. It needs the `-compat` image, which carries the gcloud CLI.
3. The adapter reads an object's time through the client library; its own parsing is gone.

## Consequences

1. The `-compat` image is about 195 MB to download.
2. floci-gcp is before 1.0, and its own compatibility tests have no .NET client. Our contracts are what shows an upgrade broke something.
3. A startup file that lists buckets was added after 0.16.0. Once released it can replace the script and the `-compat` image.
