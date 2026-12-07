# 0001: Wolverine for command dispatch and background jobs

Date: 2026-12-06. Status: accepted, pending the Phase 0 check below.

## Context

The architecture puts a mediator between transports (web UI, HTTP API, MCP tools) and use-case handlers. The app is also heavy on reliable background work: imports, image variants, pantry photo reads, embeddings, plan generation, connector sync. The first draft chose martinothamar/Mediator plus a hand-built job queue on a Postgres table.

## Decision

Use Wolverine for both in-process dispatch and durable background work, with its Postgres-backed inbox and outbox.

## Why

1. It replaces two components, one of which we would have written and tested ourselves.
2. The outbox makes "save the data and enqueue the job" atomic.
3. Retries, scheduling and error handling come built in.
4. Convention-based handlers need no marker interfaces and are easy to test as plain methods.
5. MIT licence. MediatR is commercial from v13.

## Costs accepted

1. Wolverine is a framework. Its conventions reach into the application layer and it cannot be swapped out quickly.
2. Convention discovery and generated code are harder to trace than explicit interfaces.

## Constraints

1. Transports call only `IMessageBus`.
2. Handlers reach the outside world only through ports.
3. `Domain` and `Kitchen` do not reference Wolverine.

## Phase 0 check

Wolverine running on .NET 11 with EF Core 11 transactional middleware, started under the Aspire AppHost, exercised from a TUnit test. .NET 11 support was unconfirmed on the decision date.

## Fallback

martinothamar/Mediator for dispatch and a jobs table with `FOR UPDATE SKIP LOCKED` for background work.
