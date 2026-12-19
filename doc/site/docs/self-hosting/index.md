---
title: Self-hosting
description: What you run to host Kung Food yourself, what you need, and where the images come from.
---

# Self-hosting

Kung Food runs on your own server, and your recipes stay there. This guide takes you from an empty machine to a site your household signs in to.

:::caution[Early days]

Kung Food is in active development. The compose file below is started and checked on every change, but nobody has yet run this whole guide on a real server with a real domain. Expect rough edges, and [open an issue](https://github.com/chrisdrobison/kung-food/issues) when you hit one.

:::

## What you run

| Part | What it does |
|---|---|
| **API** | Serves the web app, the HTTP API and the MCP server, from one address. |
| **Migrator** | Brings the database up to date, then exits. It runs before every start of the API. |
| **Postgres** | Holds everything except files. |
| **A blob store** | Holds photos and uploads. An S3-compatible store, or a Google Cloud Storage or Firebase Storage bucket. |
| **A reverse proxy** | Gives the site HTTPS. You bring this one. |

## What you need

- A Linux machine on x86-64 with Docker Engine and Docker Compose 2.24 or later.
- A domain name, such as `recipes.example.com`, that points at the machine.
- A reverse proxy that gets a TLS certificate for it, such as [Caddy](https://caddyserver.com).

Memory and disk needs have not been measured yet.

The images are built for `linux/amd64` only. An ARM machine, such as a Raspberry Pi, runs them only under emulation.

## The images

Two images, built from the same commit and given the same tag:

- `ghcr.io/chrisdrobison/kung-food`: the API with its web app.
- `ghcr.io/chrisdrobison/kung-food-migrator`: the migrator.

A tag is the build date and a run number, such as `2026.12.18.1`. There is no `latest`, so you always name the build you run. Find the newest tag on the [package page](https://github.com/chrisdrobison/kung-food/pkgs/container/kung-food).

Both packages are public: pulling needs no login. Images are published by hand, not on every change ([ADR 0107](https://github.com/chrisdrobison/kung-food/blob/main/doc/decisions/0107-container-images.md)).

## The steps

1. [Run it with Docker Compose](./compose.md).
2. [Put it behind HTTPS](./proxy.md).
3. [Plan backups and upgrades](./backups-and-upgrades.md).

Not using Compose? [The parts, one by one](./without-compose.md) says what each program needs.
