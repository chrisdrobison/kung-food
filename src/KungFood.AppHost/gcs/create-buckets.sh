#!/bin/sh
# Creates the private blob bucket once the Cloud Storage emulator is serving. The API never creates a bucket.
set -eu

bucket="${BLOB_BUCKET:-blobs}"

# No bucket is public in any environment, the emulator included.
gcplocal storage buckets create "gs://$bucket" \
  --uniform-bucket-level-access \
  --public-access-prevention

echo "ready: gs://$bucket"
