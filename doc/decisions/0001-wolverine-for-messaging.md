# 0001: Wolverine for command dispatch and background jobs

Date: 2026-12-06. Status: accepted. The Phase 0 check passed on 2026-12-07, with caveats listed under Check results. The fallback was not adopted.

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

## Check results

Run on 2026-12-07 (issue 40; results recorded for issue 65). Outcome: **pass**. The fallback below was not adopted, and nothing in the check failed. Caveats and numbers follow.

Versions: `WolverineFx`, `WolverineFx.EntityFrameworkCore`, `WolverineFx.Postgresql` and `WolverineFx.RuntimeCompilation`, all 6.67.1, the latest stable release. Those packages ship net9.0 and net10.0 assets only, and depend on EF Core 10.0.4 as a minimum. They run on net11.0 with EF Core 11.0.0 and Npgsql 11.0.0 without any change. Version 7.0.0-rc.7 is the first build that lists net11.0 and EF Core 11, but it is a release candidate and we do not use it. Moving to 7.0 once it is stable is a version bump to check, not a rewrite.

What passed, as integration tests against the Postgres that Aspire starts:

1. A command whose handler saves data and publishes a follow-up commits both. The follow-up handler runs (observed with Wolverine's tracking API, no sleeps).
2. A handler that saves, publishes, then throws leaves no row, no stored envelope, and the follow-up never runs. Removing the transactional middleware makes this test fail, so it does test the middleware.
3. A follow-up message scheduled in the durable store survives stopping the host. A fresh host started on the same store handles it. This is a host restart inside the test process, not a restart of the API container.
4. The API started by Aspire is healthy with Wolverine enabled, and the Migrator has created Wolverine's tables before it starts.
5. Starting a host when the tables are missing fails, and creates nothing.

Caveats:

1. Core `WolverineFx` no longer includes the Roslyn code compiler. Without `WolverineFx.RuntimeCompilation`, start-up throws. The alternative is pre-generating code with `codegen write` and `TypeLoadMode.Static`, which we have not tried.
2. `WolverineFx.RuntimeCompilation` pulls Microsoft.CodeAnalysis 5.0.0 while EF Core Design 11 pulls 5.9.0, which trips NU1608 (an error under warnings as errors). `Directory.Packages.props` turns on central transitive pinning and pins the Roslyn family to 5.9.0.
3. The Web tests that boot the API without a database call `DisableAllWolverineMessagePersistence()`, because Wolverine now checks its tables at start-up.

Runtime async: no problem found. Every project, including the one holding the handlers, is built with `runtime-async=on` and no project opted out. Wolverine generated and compiled handler code at runtime with Roslyn and ran it. `UseRuntimeAsync=false` was not needed.

Schema handling: the API sets `AutoBuildMessageStorageOnStartup = AutoCreate.None`. Wolverine's own start-up check then throws if its tables are missing, so the API fails fast and does not self-heal. The Migrator calls Wolverine's resource setup (`IHost.SetupResources()`, which applies only additive changes and never drops data), so the tables are created and kept current by the same tool that defines them. We did not put them in an EF Core migration, which would tie our migration history to Wolverine's internal schema across upgrades.

Cold cost: with the Roslyn compiler, the first command in a fresh process took about 3.5 seconds, because it compiles the handler code. Building and starting a host took about 0.4 seconds the first time in a process and 30 to 50 milliseconds after that. Measured on one Apple silicon laptop in the test process, not under the AppHost. Pre-generated code would remove the first-command cost. These three figures were taken when the check was written; no test keeps measuring them and they were not repeated for issue 65.

Test durations, from the TRX reports of three runs of `dotnet test --project tests/KungFood.Integration.Tests` on 2026-12-07 (Debug build, Apple M1 Max, 10 cores, Postgres already started by the AppHost):

| Check | Duration |
|---|---|
| Command commits its data and runs the follow-up | 0.19 to 0.23 s |
| Handler throws after publishing: no row, no envelope, no follow-up | 0.39 to 0.42 s |
| Start without the tables fails and creates nothing | 0.25 to 0.33 s |
| Scheduled message survives a host restart and is handled | 9.7 to 10.2 s, of which 8 s is the delay the test schedules and waits out |

The same tests pass in the `Integration tests` job in CI (ubuntu-latest, x64) in every successful run on `main` from 47882802001 to 47938188736 (12 runs). Start-up time of the whole system for that tier is in [ADR 0016](0016-aspire-testing-starts-the-system.md).

Not measured: restarting the API container itself (the restart test stops and starts a host inside the test process); throughput, latency or memory of the bus and outbox under load; more than one node reading the same outbox; pre-generated handler code; Wolverine 7.0 once stable.

## Note, 2026-12-13: Wolverine 7.1.1

Moved from 6.67.1 to 7.1.1 (issue 260), the newest stable patch of the 7.x line: it takes JasperFx 3.24.2 and Weasel 10.0.3, lists net11.0 and needs the EF Core 11, Npgsql 11 and Roslyn 5.9.0 we already use. No handler changed. What changed around them:

1. Production now starts from pre-generated handler code ([ADR 0066](0066-pre-generated-handler-code-in-production.md)); Development and the tests still compile at run time.
2. `WolverineFx.Analyzers` is a dependency. Its three hits, all `WOLV0004` in test files, were fixed, none turned off.
3. `EnableRelayOfUserName` is off: nothing reads a user name from message headers.
4. The Roslyn pin in `Directory.Packages.props` is gone; 7.1.1 and EF Core Design 11 both ask for 5.9.0.
5. A database made by 6.67.1 was taken through the 7.1.1 Migrator once: it added the two deduplication tables, the `timestamp` columns, `group_id`, `load_factor` and the dead letter columns, and the application role could use every table. Nothing else is needed on an install: [the Migrator README](../../src/KungFood.Migrator/README.md#upgrading-a-database-made-by-wolverine-6).
6. Wolverine 7 deletes a dead letter 10 days after it was written; 6.x kept them. We take the default. `DeadLetterQueueExpirationEnabled` turns it off.

## Note, 2026-12-22: Wolverine 7.3.0

Moved from 7.1.1 to 7.3.0, which takes JasperFx 3.34.1 and Weasel 10.3.0. No code changed: most of the behaviour changes in 7.2 and 7.3 are in Wolverine.Http, sagas and external transports, which we do not use. What reaches us:

1. After a restart, outbox recovery drains a backlog page after page (up to 100 pages a pass) instead of one page per poll. We take the default.
2. Wolverine reads the current time from the registered `TimeProvider`, and judges stale inbox and outbox rows by the database's clock.
3. A database made by the 7.1.1 Migrator was taken through the 7.3.0 Migrator once: the `wolverine` schema did not change, and the waiting inbox and outbox rows were kept.

## Fallback

martinothamar/Mediator for dispatch and a jobs table with `FOR UPDATE SKIP LOCKED` for background work.
