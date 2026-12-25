---
title: Run it on Kubernetes with Helm
description: Install Kung Food on a Kubernetes cluster with the Helm chart, with its own Postgres or yours.
---

# Run it on Kubernetes with Helm

The chart in [`deploy/helm/kung-food`](https://github.com/chrisdrobison/kung-food/tree/main/deploy/helm/kung-food) runs the API, the migrator, Postgres and a blob store. CI installs it on [k3s](https://k3s.io) with freshly built images on every change.

:::caution[Early days]

The chart hasn't been run on a public cluster with a real domain and TLS, with a blob store other than its own, or through a restore from a backup. [Open an issue](https://github.com/chrisdrobison/kung-food/issues) if you hit a problem.

:::

## Requirements

- Kubernetes 1.27+ with an x86-64 node, and a default storage class or one you name.
- [Helm](https://helm.sh/docs/intro/install/) 3.8+.
- For anything but a local trial: a domain name and an ingress controller with a TLS certificate.

## Installation

The chart is published as `oci://ghcr.io/chrisdrobison/charts/kung-food`, together with the [container images](./index.md#container-images) it runs. Its version is the image tag as three numbers: chart `2026.1221.2` runs the images tagged `2026.12.21.2`. Helm installs the newest version unless you pass `--version`.

The first published chart follows the next image build. If Helm can't find it yet, install [from a clone](#from-a-clone).

```bash
kubectl create namespace kung-food
```

### Local trial

Every value has a default:

```bash
helm install kung-food oci://ghcr.io/chrisdrobison/charts/kung-food --namespace kung-food
kubectl --namespace kung-food rollout status deployment/kung-food
kubectl --namespace kung-food port-forward service/kung-food 8080:80
```

Open `http://localhost:8080`. The first start pulls images, migrates the database and loads the food catalogue, which takes a few minutes.

### On a domain

Create `values.yaml`:

```yaml
host: recipes.example.com
ingress:
  enabled: true
  className: traefik
  annotations:
    cert-manager.io/cluster-issuer: letsencrypt
```

```bash
helm upgrade --install kung-food oci://ghcr.io/chrisdrobison/charts/kung-food \
  --namespace kung-food --values values.yaml
```

The certificate is read from the Secret `kung-food-tls`; set `ingress.tls.secretName` to use another. The ingress controller must meet the same [requirements as any proxy](./proxy.md#other-proxies). For a Gateway or a tunnel, leave the Ingress off and route to port 80 of the `kung-food` Service.

:::warning

Set the final `host` before anyone signs up. Passkeys are bound to it; changing it invalidates every passkey.

:::

The first account becomes the [instance admin](./admin/index.md). See [Create the first account](./compose.md#4-create-the-first-account) for restricting sign-ups.

### From a clone

With Git, install the chart in the repository, such as to change it:

```bash
git clone --depth 1 https://github.com/chrisdrobison/kung-food.git && cd kung-food
helm dependency update deploy/helm/kung-food
helm upgrade --install kung-food deploy/helm/kung-food --namespace kung-food
```

It may name older images than the ones you run. Set `image.tag` to at least your current tag, since an older image can't use a newer database, and remove it when you go back to the published chart.

## Values

The commonly changed values. Choose the volume sizes before installing: Kubernetes refuses an upgrade that changes them. [`values.yaml`](https://github.com/chrisdrobison/kung-food/blob/main/deploy/helm/kung-food/values.yaml) lists all of them.

| Value | Default | Purpose |
|---|---|---|
| `host` | `localhost` | Host name of the site, with no scheme or port |
| `origin` | `https://<host>` | Public origin, if it differs, such as for another port |
| `image.tag` | the chart's `appVersion` | [Image tag](./index.md#container-images) of the API and the migrator |
| `settings` | `{}` | Other API settings, by [environment variable](../configuration/reference.md) |
| `extraEnvFrom` | `[]` | Secrets and config maps with more API settings |
| `secrets.create` | `true` | Generate the secrets |
| `postgres.enabled` | `true` | Run Postgres in the release |
| `postgres.postgresql.persistence.size` | `10Gi` | Postgres volume |
| `blobstore.enabled` | `true` | Run a blob store in the release |
| `blobstore.persistence.size` | `10Gi` | Blob volume |
| `ingress.enabled` | `false` | Create an Ingress |

### API settings

Put plain settings in `settings` and secret ones in a Secret:

```bash
kubectl --namespace kung-food create secret generic kung-food-api \
  --from-literal=Models__Anthropic__ApiKey=<your Anthropic API key>
```

```yaml
settings:
  Admin__FirstAdminEmail: ana@example.com
  Models__Provider: Anthropic
extraEnvFrom:
  - secretRef:
      name: kung-food-api
```

After changing a Secret, restart the API: `kubectl --namespace kung-food rollout restart deployment/kung-food`.

## Postgres

By default the chart installs the [pgvector chart](https://artifacthub.io/packages/helm/cagriekin/pgvector) as one Postgres 18 pod. Its values go under `postgres`. One of its init containers runs as root, so the namespace can't enforce the `restricted` Pod Security Standard.

### Using an existing Postgres

The server must meet the [Postgres requirements](./without-compose.md#postgres): version 18, pgvector, and a role that can create extensions and roles.

```bash
kubectl --namespace kung-food create secret generic kung-food-database \
  --from-literal=password=<the owner's password>
```

```yaml
postgres:
  enabled: false
externalDatabase:
  host: db.example.com
  database: kungfood
  ownerUsername: postgres
  ownerPasswordSecret:
    name: kung-food-database
  connectionOptions: SSL Mode=Require
```

To verify the server's certificate, mount its CA with `extraVolumes` and `extraVolumeMounts` and name it in `connectionOptions`: `SSL Mode=VerifyFull;Root Certificate=/certs/ca.crt`.

Only the migrator connects as the owner. It creates the database if it is missing, and the `kungfood_app` role, which the API connects as. That role belongs to the whole server, so two Kung Food installations can't share one Postgres server.

## Blob store

By default the chart runs [versitygw](https://github.com/versity/versitygw) with one volume, whose file system must support extended attributes; many NFS servers don't. The API's AWS credentials are then the store's own, so Amazon Bedrock as the [model provider](../configuration/index.md#example-choose-a-model-provider) needs another blob store.

### Amazon S3 and compatible stores

Create the bucket, then:

```yaml
blobstore:
  enabled: false
settings:
  AWS__Region: us-east-1
  BlobStore__Bucket: my-kung-food-photos
extraEnvFrom:
  - secretRef:
      name: kung-food-blobs # AWS_ACCESS_KEY_ID and AWS_SECRET_ACCESS_KEY
```

For a store other than Amazon S3, see its [settings](./without-compose.md#blob-store).

### Firebase Storage or Google Cloud Storage

Create the bucket and a service account key as in [Deploying without Compose](./without-compose.md#google-cloud-storage-or-firebase-storage), and put the key in a Secret:

```bash
kubectl --namespace kung-food create secret generic kung-food-gcs \
  --from-file=key.json=<path to the key>
```

```yaml
blobstore:
  enabled: false
settings:
  BlobStore__Provider: GoogleCloudStorage
  BlobStore__Bucket: my-project.firebasestorage.app
  GOOGLE_APPLICATION_CREDENTIALS: /var/secrets/gcs/key.json
extraVolumes:
  - name: gcs-key
    secret:
      secretName: kung-food-gcs
extraVolumeMounts:
  - name: gcs-key
    mountPath: /var/secrets/gcs
    readOnly: true
```

On GKE, workload identity needs no key: leave out `GOOGLE_APPLICATION_CREDENTIALS`, `extraVolumes` and `extraVolumeMounts`, and set `serviceAccount.annotations`.

## Secrets

The first install generates every password and key in the Secret `kung-food-secrets`. Upgrades reuse it, and `helm uninstall` leaves it and the volumes behind, so installing again under the same release name and namespace finds its data.

Tools that render the chart without reading the cluster, such as Argo CD, would generate new secrets on every sync. For those, set `secrets.create=false` and create the Secret first:

```bash
kubectl --namespace kung-food create secret generic kung-food-secrets \
  --from-literal=app-password=$(openssl rand -hex 32) \
  --from-literal=oauth-key-secret=$(openssl rand -hex 32) \
  --from-literal=data-protection-key-secret=$(openssl rand -hex 32) \
  --from-literal=blob-access-key=$(openssl rand -hex 10) \
  --from-literal=blob-secret-key=$(openssl rand -hex 32) \
  --from-literal=postgres-username=postgres \
  --from-literal=postgres-database=kungfood \
  --from-literal=postgres-password=$(openssl rand -hex 32) \
  --from-literal=postgres-chart-app-password=$(openssl rand -hex 32) \
  --from-literal=postgres-chart-pgpool-password=$(openssl rand -hex 32)
```

The `blob-` keys are needed only with `blobstore.enabled`, and the `postgres-` keys only with `postgres.enabled`.

## Upgrades

1. [Back up](#backups) the database, the blobs and the Secret.
2. Run `helm upgrade kung-food oci://ghcr.io/chrisdrobison/charts/kung-food --namespace kung-food`, with `--values values.yaml` if you use one. It takes the newest chart and, unless you set `image.tag`, the images made with it.

The API stops, the new migrator runs, then the new API starts. Migrations can't be rolled back except by restoring a backup, so `helm rollback` to an older image isn't supported.

The API always runs as a single replica: SignalR uses in-memory state.

## Backups

Dump the database, roles included, and save the Secret:

```bash
kubectl --namespace kung-food exec kung-food-postgres-0 --container postgresql -- \
  pg_dumpall -U postgres > kung-food.sql
kubectl --namespace kung-food get secret kung-food-secrets --output yaml > kung-food-secrets.yaml
```

Back up the volume `blobs-kung-food-blobstore-0` with your storage provider's snapshots. A file copy must keep extended attributes, which hold each photo's content type.

## Recovering admin access

The [`grant-admin` command](./admin/index.md#recovering-admin-access) runs in a pod of its own, with the image tag you run, which `helm list` shows as the app version:

```bash
kubectl --namespace kung-food run grant-admin --rm --stdin --restart=Never \
  --image=ghcr.io/chrisdrobison/kung-food-migrator:<tag> \
  --env="ConnectionStrings__kungfood=Host=kung-food-postgres;Database=kungfood;Username=postgres;Password=$(kubectl --namespace kung-food get secret kung-food-secrets --output jsonpath='{.data.postgres-password}' | base64 --decode)" \
  -- grant-admin ana@example.com
```

With an external Postgres, use its host, owner and password in the connection string.

## Uninstalling

`helm uninstall kung-food --namespace kung-food` removes everything but the data. To delete that too, permanently:

```bash
kubectl --namespace kung-food delete secret/kung-food-secrets \
  pvc/data-kung-food-postgres-0 pvc/blobs-kung-food-blobstore-0
```
