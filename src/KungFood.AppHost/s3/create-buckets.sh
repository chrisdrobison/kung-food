#!/bin/bash
# Creates the private blob bucket once the S3 emulator's edge port is serving. The API never creates a bucket.
set -euo pipefail

bucket="${BLOB_BUCKET:-blobs}"
s3="aws --endpoint-url http://localhost:4566 s3api"

# Idempotent in the default region, so it reruns safely.
$s3 create-bucket --bucket "$bucket"

# No bucket is public in any environment, the emulator included.
$s3 put-public-access-block \
  --bucket "$bucket" \
  --public-access-block-configuration \
      "BlockPublicAcls=true,IgnorePublicAcls=true,BlockPublicPolicy=true,RestrictPublicBuckets=true"

echo "ready: s3://$bucket"
