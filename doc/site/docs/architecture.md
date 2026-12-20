---
title: Architecture
description: How Kung Food is put together, and why.
---

# Architecture

Kung Food is a .NET API, a Vue web app and a Postgres database. The API uses ports and adapters, organized into vertical slices.

```mermaid
flowchart TB
    subgraph In["Entry points"]
        direction LR
        UI["Web app"] --> API["HTTP API"] ~~~ MCP["MCP server"]
    end

    BUS{{"Wolverine message bus"}}

    subgraph Core["Core"]
        direction LR
        INT["Interactors"] --> DOM["Domain, Kitchen"]
        INT --> PORTS["Repositories (ports)"]
    end

    subgraph Out["Data sources"]
        direction LR
        PG[("Postgres")] ~~~ S3[("Blob store")] ~~~ LLM["Models"] ~~~ MORE["Images, pages, notices"]
    end

    In --> BUS --> Core --> Out
```

## Layers

Dependencies point inward: Domain, then Application and Repositories, then Interactors, then the Web host. A project may reference only projects in the rings inside it, and an architecture test fails the build otherwise. Domain logic has no dependency on the database, web framework or model providers, so it is tested directly and adapters can be replaced without touching it.

| Project | Contains |
|---|---|
| Domain | Recipes, plans, households and their rules. No I/O. |
| Kitchen | Quantities, units, scaling, rounding and ingredient-line parsing. No I/O. |
| Application | Each slice's commands, queries and error types. |
| Repositories | Port interfaces for everything external: persistence, blob storage, models. |
| Interactors | Command and query handlers. |
| Web | The host: controllers, the MCP server and composition. |

The [project map](https://github.com/chrisdrobison/kung-food/blob/main/doc/architecture/projects.md) shows every reference.

## Slices and the message bus

Code is organized by feature. A slice such as Recipes or Shopping has its messages in Application and a single handler class in Interactors, with one `Handle` method per message.

Requests flow one way: controller or MCP tool → Wolverine → slice handler → port → adapter. Controllers and MCP tools only map and dispatch, so the web app and MCP clients get identical behaviour.

Background work, such as resizing a photo or processing an import, is also a message. The queue is durable in Postgres.

## Household scoping

Every command and query is scoped to a household. Messages carry the caller and the household, and every port method takes the household. Tests fail on any message or table that isn't scoped.

## Data sources

Each type of external system has its own library under `src/DataSources`: Postgres, the blob store, image processing, page fetching, document parsing, model providers and SignalR notices. Adapters are internal; the rest of the code sees only the ports.

## AI models

Handlers call models only through a single model gateway that supports several providers. A decorator enforces each household's monthly spending cap and records the cost of every call.

Deterministic code runs first; models fill gaps. Model output is flagged as such and saved only when a member accepts it. Models never do quantity arithmetic.

## Kitchen engine

Kitchen handles quantity maths: exact fractions, unit conversion, scaling, and rounding to practical kitchen measures. Quantities are stored exactly and rounded only for display.

The web app has a TypeScript port of Kitchen so scaling works offline. The C# engine is authoritative; both implementations run the same golden fixtures in `src/fixtures/kitchen`. Changes to the maths start with the fixtures.

## Web app

Vue 3, TypeScript, Vite and Nuxt UI, packaged as an installable PWA that caches opened recipes for offline reading.

The web app calls the API through a client generated from the OpenAPI document. Feature code uses the project's UI wrapper components, not Nuxt UI directly. Live updates, such as another member checking off a shopping item, arrive over SignalR.

## Aspire

The Aspire AppHost defines and starts the whole system: Postgres, an S3 emulator, Mailpit, the migrator, the API and the web app. Integration and acceptance tests start the same AppHost.

## Further reading

- [Architecture overview](https://github.com/chrisdrobison/kung-food/blob/main/doc/architecture/README.md)
- [Architecture decision records](https://github.com/chrisdrobison/kung-food/blob/main/doc/decisions/README.md)
- [Original architecture plan](https://github.com/chrisdrobison/kung-food/blob/main/doc/plans/01-architecture.md)
