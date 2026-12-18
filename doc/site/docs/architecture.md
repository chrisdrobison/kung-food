---
title: Architecture
description: How Kung Food is put together, and why.
---

# Architecture

Kung Food is one .NET API, a Vue web app and a Postgres database. The API is built as ports and adapters, cut into vertical slices.

```mermaid
flowchart TB
    subgraph In["Ways in"]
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

## Layers point inward

The projects form rings: Domain in the middle, then Application and Repositories, then Interactors, then the Web host. Each ring may use only the rings inside it.

So the rules of cooking never depend on a database, a web framework or a model provider. They can be tested by calling them directly, and an outside system can be swapped without touching them. An architecture test fails the build when a reference points the wrong way.

| Project | Holds |
|---|---|
| Domain | Recipes, plans, households and their rules. No IO. |
| Kitchen | Quantities, units, scaling, rounding and reading ingredient lines. No IO. |
| Application | The commands, queries and refusals of each slice. |
| Repositories | The ports: interfaces for everything outside, such as storing a recipe or calling a model. |
| Interactors | The handlers that carry out each command and query. |
| Web | The only host: controllers, the MCP server and the wiring. |

The [project map](https://github.com/chrisdrobison/kung-food/blob/main/doc/architecture/projects.md) shows every reference.

## Slices and the message bus

The code is cut by feature, not by layer type. A slice such as Recipes or Shopping has its messages in Application and one handler class in Interactors, with one `Handle` method per message.

A request travels one way: a controller or MCP tool, then the Wolverine message bus, then the slice's handler, then a port, then its adapter. Controllers and MCP tools only translate and send. They hold no logic, so the web app and an assistant get the same behaviour.

Background work, such as sizing a photo or reading an import, is a message too. Its queue is kept in Postgres, so it survives a restart.

## Households

Every command and query is scoped to one household. A message carries who is asking and for which household, and every port method takes the household. Tests fail on a message or a table that is not scoped.

## Data sources

Each kind of outside system has its own library under `src/DataSources`: Postgres, the blob store, image processing, page fetching, document reading, the model providers and live notices. Adapters are internal, so the rest of the code sees only the ports.

## Models: AI proposes, people approve

Handlers reach a model only through one model gateway, which works with several providers. A wrapper around it enforces each household's monthly spending cap and records the cost of every call.

Code reads first, and a model only fills gaps. What a model gives is marked as such and saved only when a member accepts it. A model never does quantity arithmetic.

## The Kitchen engine

Kitchen does the quantity maths: exact fractions, unit conversion, scaling and rounding to measures a cook owns. Amounts are stored exactly and rounded only when shown.

The web app has a TypeScript port of Kitchen, so scaling works offline. The C# engine is the authority. Both must pass the same golden fixtures: tables of inputs and expected outputs in `src/fixtures/kitchen`. A change to the maths changes the fixtures first.

## The web app

The web app is Vue 3 with TypeScript, Vite and Nuxt UI. It is a progressive web app: it installs on a phone and reads recipes you have opened while offline.

It calls the API only through a client generated from the API's OpenAPI document. Features use the project's own UI wrappers, never Nuxt UI directly. Live changes, such as another member ticking the shopping list, arrive as SignalR notices.

## Aspire runs everything

The Aspire AppHost declares and starts the whole system: Postgres, a local S3 emulator, Mailpit to catch email, the migrator, the API and the web app. The integration and acceptance tests start the same AppHost, so tests run what developers run.

## Read more

- [Architecture overview](https://github.com/chrisdrobison/kung-food/blob/main/doc/architecture/README.md): the rules every change meets.
- [Decisions](https://github.com/chrisdrobison/kung-food/blob/main/doc/decisions/README.md): every architecture decision record, with its reasons.
- [Architecture plan](https://github.com/chrisdrobison/kung-food/blob/main/doc/plans/01-architecture.md): the original design.
