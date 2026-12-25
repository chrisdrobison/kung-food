# 0191: A Helm chart for Kubernetes, with an optional Postgres, installed on every change

Date: 2026-12-25. Status: accepted. Built by issue 591. Added later: see [ADR 0193](0193-the-chart-is-published-with-the-images.md) for publishing the chart, which changes decision 7 and consequences 2 and 4.

## Context

The compose file ([ADR 0118](0118-a-compose-file-checked-on-every-change.md)) covers one machine. On Kubernetes a reader had only the list of what each component needs. Some already run Postgres in the cluster or as a service; others have none.

Postgres needs pgvector (the compose file runs `pgvector/pgvector:pg18`). Three charts could give it: `cagriekin/pgvector`, one maintainer, Apache-2.0, released often, on the stock `pgvector/pgvector` image; Bitnami's `postgresql`, which has no pgvector image of its own and would need its image replaced; CloudNativePG, the most used, which needs an operator installed in the cluster first.

## Decision

1. **`deploy/helm/kung-food` is one chart** with the API, the migrator, a blob store and Postgres. Installed with no values it works through a port-forward on `localhost`.
2. **Postgres is `cagriekin/pgvector` under the alias `postgres`, on by default**, pinned to an exact version. Its high availability is off, so it is one pod of the stock image. `postgres.enabled=false` leaves it out, and `externalDatabase` names a server; a missing host or password Secret fails the install with the value's name.
3. **The migrator is an init container of the API**, after a wait for Postgres, and the Deployment is one replica with `Recreate`. So every API start follows a finished migration of the same tag, and the old API has stopped. A Helm hook cannot do it: before the install there is no Postgres in the release, and after it `--wait` waits for an API that has no schema.
4. **The bucket is made by an init container too**, with the AWS CLI, as the compose file's job does.
5. **One Secret holds every generated value**, the Postgres chart's included, under a fixed name because that chart cannot take a computed one. The template reads the live Secret and keeps what is there. The Secret has `helm.sh/resource-policy: keep`, since the volumes outlive an uninstall and open only with those values. `secrets.create=false` is for tools that render without a cluster.
6. **Passwords go in `PGPASSWORD`**, not in the connection string, so an owner's password may hold any character.
7. **`appVersion` names a published image tag**, the default of `image.tag`. It is raised by hand after the Images workflow has run.
8. **`./build.ps1 Test-Chart` checks the chart.** It builds the images of the commit, starts k3s in one Docker container, and serves the site through its Traefik ingress. It installs with the defaults, upgrades, uninstalls and installs again on the volumes and Secret left behind, then installs with an external Postgres (the first release's server, another database). After each, `/health`, `/` and the OAuth issuer are checked as for the compose file; after the upgrade and the second install the Secret and the server's stored signing key must be the same. It also renders the chart to see a missing external host refused and `secrets.create=false` make no Secret. Every Helm command that reaches a cluster names the check's own kubeconfig. The cluster's eviction for a full disk is off, as in kind. A `Chart` job in `ci.yml` runs it with the Compose job.

## Consequences

1. The Postgres chart has one maintainer. If it goes away, the replacement is a StatefulSet of the same image, and existing volumes need its layout (`pgdata` under the mount, user 101).
2. The chart is installed from a clone; it is not in a registry.
3. Two releases in one namespace need different Secret names, set in two values; the chart refuses when they differ.
4. The check runs the images of the commit, never the published tag in `appVersion`. A chart change that needs a newer image must wait for that image, or raise `appVersion` with it.
5. The API pod's init container holds the database owner's password; the API's own container does not.
