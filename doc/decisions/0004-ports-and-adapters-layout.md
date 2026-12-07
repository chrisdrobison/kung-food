# 0004: Ports in their own library, one library per data source, one handler class per slice

Date: 2026-12-07. Status: accepted. Supersedes the earlier layout in which ports were interfaces inside `KungFood.Application` and a single Infrastructure project held every adapter.

## Context

The first layout had `Application` define ports and hold handlers, and one `Infrastructure` project implement them all. That would have put Postgres, S3, model providers, page fetchers, Drive and CalDAV in one project, with every package any of them needs, and let a handler or an adapter reach into the other. The architecture tests could only say "Infrastructure may reference Application", which is the wrong direction for an adapter. Handlers were written as one class per message, which scatters a slice across many files.

The reference for this layout is the owner's own `accidents-diy-app`, where the same structure has been enforced by architecture tests for a while.

## Decision

1. **`KungFood.Application` holds messages only**: commands, queries, their result types and refusals, in `Application/<Slice>/`, one type per file. No handlers, no ports. It references `Domain` and `Kitchen`.
2. **`KungFood.Repositories` holds the ports**: interfaces only, a flat folder, one interface per file, over Domain types and native .NET types. It references `Domain` and `Kitchen` and no package.
3. **`KungFood.Interactors` holds the handlers**, the services handlers share, and the Wolverine setup (`AddKungFoodInteractors`). It references `Application`, `Domain`, `Kitchen`, `Repositories` and the `WolverineFx` package, and never EF Core, Npgsql or a data source.
4. **One library per data source type**, under `src/DataSources/KungFood.DataSources.<Type>`: Postgres now, later a blob store, model providers and page fetchers. A data source references `Domain`, `Kitchen` and `Repositories`, never `Application`. Its adapters are `internal sealed`, and it registers itself with one `AddKungFood<Type>(this IHostApplicationBuilder)` method.
5. **One handler class per slice**: `[WolverineHandler] public static class <Slice>Handlers` in `Interactors/<Slice>/<Slice>Handlers.cs`, with one `Handle` overload per command or query.
6. **The Postgres data source also provides Wolverine's durability** (message store in the `wolverine` schema, EF Core transactions, durable local queues) as `UseKungFoodPostgres(this WolverineOptions, ...)`. The host passes it to `AddKungFoodInteractors`. Interactors know nothing of Postgres.
7. `KungFood.Web` is the composition root. It references `Application`, `Interactors`, `Contracts`, `ServiceDefaults` and the data sources.

The Infrastructure project is deleted.

## Why

1. Each rule is a project reference or a package, so the architecture tests can enforce it by reading csproj files and the restored package graph, rather than by convention.
2. An adapter that cannot name `Application` cannot depend on a use case, so adapters stay replaceable and testable on their own.
3. A data source's packages stay in that data source. Adding S3 does not make Postgres or the handlers resolve the AWS SDK.
4. A slice is two folders: its messages in `Application`, its handlers in `Interactors`. One handler class per slice keeps the use cases that share a slice's services and ports in one file.
5. Wolverine discovery is explicit. `[WolverineHandler]` on one class per slice means discovery never depends on a naming convention, and an architecture test fails a handler that lacks it or lives outside `Interactors`.

## Costs accepted

1. Two more projects than before (`Repositories`, `Interactors`), and a project per data source.
2. A port and its adapter are in different projects, so adding one touches both.
3. Wolverine cannot construct an adapter that is `internal` to a data source. If generated handler code needs one, register it with `AlwaysUseServiceLocationFor<T>()` in `AddKungFoodInteractors`, only when a real dispatch fails.

## Enforced by

`tests/KungFood.Architecture.Tests`: the allowed-references table, package purity for `Domain`, `Kitchen`, `Application`, `Repositories` and `Interactors`, `Repositories` declares only interfaces, a data source cannot reference `Application`, `Interactors` cannot reference a data source, handlers live only in `Interactors` and are named `<Slice>Handlers` with `[WolverineHandler]`, and one top-level type per file.
