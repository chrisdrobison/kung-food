---
title: Self-hosting
description: Components, requirements and container images for hosting Kung Food.
---

# Self-hosting

Kung Food runs on your own server; your data never leaves it.

:::caution[Early days]

Kung Food is in active development. CI starts the compose file and the Helm chart on every change, but this guide hasn't yet been run end to end on a real server with a real domain. [Open an issue](https://github.com/chrisdrobison/kung-food/issues) if you hit a problem.

:::

## Components

| Component | Role |
|---|---|
| **API** | Serves the web app, HTTP API and MCP server on one origin. |
| **Migrator** | Applies database migrations and exits. Runs before each API start. |
| **Postgres** | All data except files. |
| **Blob store** | Photos and uploads. Any S3-compatible store, or Google Cloud Storage / Firebase Storage. |
| **Reverse proxy** | TLS termination. Not included. |

## Requirements

For Docker Compose; for Kubernetes, see [the chart's requirements](./helm.md#requirements).

- Linux on x86-64 with Docker Engine and Docker Compose 2.24+.
- A domain name, such as `recipes.example.com`, pointing at the machine.
- A reverse proxy that obtains a TLS certificate, such as [Caddy](https://caddyserver.com).

Images are `linux/amd64` only; ARM hosts such as a Raspberry Pi need emulation. Memory and disk requirements haven't been measured.

## Container images

Two public images, built from the same commit with the same tag:

- `ghcr.io/chrisdrobison/kung-food`: the API and web app.
- `ghcr.io/chrisdrobison/kung-food-migrator`: the migrator.

Tags are the build date plus a run number, such as `2026.12.18.1`. There is no `latest` tag. The newest tag and what changed in it are on the [releases page](https://github.com/chrisdrobison/kung-food/releases). Images are published manually, not on every merge.

## Installation

1. [Run it with Docker Compose](./compose.md).
2. [Put it behind HTTPS](./proxy.md).
3. [Plan backups and upgrades](./backups-and-upgrades.md).

On Kubernetes, use the [Helm chart](./helm.md). For anything else, see [Deploying without Compose](./without-compose.md).
