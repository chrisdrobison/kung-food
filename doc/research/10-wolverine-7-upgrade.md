# Wolverine 7 upgrade

Date: 2026-12-13. Issue: 259. Question: what would moving from WolverineFx 6.67.1 to 7.0 take?

Marks: **[read]** means I read it in the linked source. **[inferred]** means my own reading of how it applies to our code. Nothing was tried: no package changed, no restore run.

## Summary

- **7.0 is out and stable.** 7.0.0 shipped on 11 December 2026. The newest are 7.0.2 (12 December) and 7.1.0 (13 December). 7.0.0-rc.10 came the day before 7.0.0. [read: [releases](https://github.com/JasperFx/wolverine/releases), [NuGet index](https://api.nuget.org/v3-flatcontainer/wolverinefx/index.json)]
- **It lists net11.0.** It needs EF Core 11 and Npgsql 11 on net11.0, and Roslyn 5.9.0. Those are the versions we already pin. [read: nuspecs below]
- **Our code touches few breaking changes.** The bus, `[WolverineHandler]`, `AddDbContextWithWolverineIntegration`, `TestMessageContext` and `DurabilityMode.Solo` are not named as changed. [read: [migration guide](https://wolverinefx.net/guide/migration)] The ones that matter to us are the new Production code generation default, the warning-level analyzer package, and schema additions.
- **Recommendation: upgrade, but not this week.** Take 7.0.2 or the next 7.x patch, once the 7.0 patches settle. There is no pull from our side: 6.x keeps P1 fixes until about June 2027 [read, see 6]. The upgrade is a good fit for the ADR 0001 promise ("a version bump to check, not a rewrite") and it gets us net11.0 assets. Do it as its own change, not mixed with other work.
- **Size [inferred]: 1 to 2 days, about 5 to 8 files.** `Directory.Packages.props`, the Roslyn pin comment, the host's code generation setup (`InteractorServices.cs` or `Program.cs`), a build or deploy step if we choose pre-generated code, the Migrator check, and a first run of `Test-Integration` and `Test-Acceptance`. No handler file should need an edit.
- **Issue 252 is not explained by anything I found.** The one matching fix (handler built lazily, race on first message) is already in 6.65.0, and we are past it. 7.0 does change the default in Production so no code is compiled at runtime, which may remove the cause if it is in Roslyn compilation. See 4.

## 1. Is 7.0 out, and what does it need?

**Released.** 7.0.0 on 11 December 2026, "the .NET 11 release", targeting net10.0 and net11.0. 7.0.1 (11 December), 7.0.2 (12 December), 7.1.0 (13 December, a minor with new Wolverine.Http features). [read: [releases](https://github.com/JasperFx/wolverine/releases)] The NuGet index also lists 7.0.0-alpha to rc.10 before it. [read: [NuGet index](https://api.nuget.org/v3-flatcontainer/wolverinefx/index.json)]

**Requirements.** From the 7.0.2 nuspecs. NuGet reads a bare version as a minimum.

| Package | Targets | Key dependencies |
|---|---|---|
| [WolverineFx 7.0.2](https://api.nuget.org/v3-flatcontainer/wolverinefx/7.0.2/wolverinefx.nuspec) | net10.0, net11.0 | JasperFx 3.24.1, JasperFx.Events 3.24.1, JasperFx.SourceGenerator 3.24.1, WolverineFx.Analyzers 7.0.2, Microsoft.Extensions.* 11.0.0 on net11.0 |
| [WolverineFx.EntityFrameworkCore 7.0.2](https://api.nuget.org/v3-flatcontainer/wolverinefx.entityframeworkcore/7.0.2/wolverinefx.entityframeworkcore.nuspec) | net10.0, net11.0 | EF Core 11.0.0 on net11.0 (10.0.4 on net10.0), Microsoft.CodeAnalysis.CSharp.Workspaces 5.9.0, Workspaces.MSBuild 5.9.0, Weasel.EntityFrameworkCore 10.0.2 |
| [WolverineFx.Postgresql 7.0.2](https://api.nuget.org/v3-flatcontainer/wolverinefx.postgresql/7.0.2/wolverinefx.postgresql.nuspec) | net10.0, net11.0 | WolverineFx.RDBMS 7.0.2, Weasel.Postgresql 10.0.2 |
| [Weasel.Postgresql 10.0.2](https://api.nuget.org/v3-flatcontainer/weasel.postgresql/10.0.2/weasel.postgresql.nuspec) | net10.0, net11.0 | Npgsql 11.0.0, Weasel.Core 10.0.2 |
| [WolverineFx.RuntimeCompilation 7.0.2](https://api.nuget.org/v3-flatcontainer/wolverinefx.runtimecompilation/7.0.2/wolverinefx.runtimecompilation.nuspec) | net10.0, net11.0 | JasperFx.RuntimeCompiler 6.0.0 |
| [JasperFx.RuntimeCompiler 6.0.0](https://api.nuget.org/v3-flatcontainer/jasperfx.runtimecompiler/6.0.0/jasperfx.runtimecompiler.nuspec) | net10.0, net11.0 | Microsoft.CodeAnalysis, .CSharp, .Scripting all 5.9.0; JasperFx 3.0.0 |

The migration guide also says JasperFx 3.0, Weasel 10.0, Marten 10.0 must move together. We use neither Marten nor Polecat. [read: [migration guide](https://wolverinefx.net/guide/migration)] The release page names JasperFx 3.24.1 and Weasel 10.0.2 for 7.0.0. [read: [7.0.0 release](https://github.com/JasperFx/wolverine/releases/tag/V7.0.0)]

**Our Roslyn pin.** Our comment says JasperFx.RuntimeCompiler wanted Roslyn 5.0.0 and EF Core Design 11 wanted 5.9.0. In 7.0.2 both ask for 5.9.0. [read: nuspecs above] [inferred] The pin would then match what the packages already want. It could be removed and the build checked for a downgrade warning (`TreatWarningsAsErrors` is on). I would leave it in during the upgrade and remove it as a second small step, so a failure points at one change.

Our other pins already fit: Npgsql 11.0.0, EF Core Design 11.0.0, Npgsql.EntityFrameworkCore.PostgreSQL 11.0.0 (`Directory.Packages.props`). The ADR 0001 note that 6.67.1 had only net9.0 and net10.0 assets, and that 7.0.0-rc.7 was the first with net11.0, now has a stable answer.

## 2. Breaking changes that touch us

Source: [migration guide, "Key Changes in 7.0"](https://wolverinefx.net/guide/migration). I read the first 100,000 of 222,615 characters of the page. The 7.0 section is at the top, but I may have missed its tail.

| Area | What the guide says | Files here that would change |
|---|---|---|
| Production code generation | `Production` profile now defaults to static, pre-generated code. If it is missing, start-up fails with `MissingPreBuiltTypesException`. Run `dotnet run -- codegen write` before deploy, or call `RestoreV6Defaults()`. [read] | `src/KungFood.Interactors/InteractorServices.cs` (or `Program.cs`) to set the mode on purpose. A build or publish step for `codegen write`. See 4. |
| Analyzers | `WolverineFx.Analyzers` is now a dependency. Rules WOLV0001 to WOLV0004 are warnings. They fail builds that treat warnings as errors. [read] | `Directory.Build.props` has `TreatWarningsAsErrors` true, so any hit breaks the build. Which files hit is unknown until the build runs. [inferred] |
| Handler discovery | Several handler types for one message now each get their own chain, transaction and queue. `MultipleHandlerBehavior` is removed. `InvokeAsync` can throw `AmbiguousHandlerChainException`. [read] | None expected. [inferred] Our slices use one `<Slice>Handlers` class with one `Handle` per message (CLAUDE.md rule 12). Not checked for message types handled in two classes. |
| `[WolverineHandler]`, `IMessageBus` | Not mentioned as changed. [read] `IMessageContext.UserName` is new. | None. |
| User name relay | `EnableRelayOfUserName` is now on, so the user name travels in message headers. [read] | Decide whether to turn it off. It would store the signed-in user name in the message store. We have not checked what that value is for us. [inferred] |
| `AddDbContextWithWolverineIntegration`, EF Core outbox | Not named. EF Core appears only for saga columns (`CompletedAt`, `LastModified`). [read] | None. We have no saga types: a search of `src` for `Saga` found none. [inferred] |
| Postgres message store | Schema additions, see 3. | `PostgresMessageStore.cs`, `KungFood.Migrator/Program.cs`: no code change expected, a run to check. |
| Local queues, cascading messages | A full durable local queue no longer blocks the publisher. Overflow waits in the inbox and is recovered later, so order can change. `LocalQueueFor<T>()` with several handler types only drains 6.x leftovers. [read] Cascading messages: not discussed in the part I read. | We call `UseDurableLocalQueues()` and return `OutgoingMessages` from handlers. Only a behaviour check, no edit. Any test that depends on queue order would show it. [inferred] |
| `DurabilityMode.Solo` | Named only in a Kafka replay note. [read] The 7.0 tracked-session change (below) may matter for tests. | `tests/KungFood.Integration.Tests/UseCases/UseCaseSystem.cs`, `tests/KungFood.Specs/Imports/ImportsSystem.cs`: run to check. |
| Tracked sessions | Behaviour changes for scheduled messages and for exceptions in stages. `playInline: true` or `IgnoreExceptionsInStages()` keeps the 6.x behaviour. [read] | `tests/KungFood.Integration.Tests/Messaging/*` if they use tracked sessions. Not checked. |
| `TestMessageContext` | Not mentioned in the guide. See 5. | None. |
| `TimeProvider` | Wolverine registers `TimeProvider.System` by default. An application registration wins. [read: [7.0.0 release](https://github.com/JasperFx/wolverine/releases/tag/V7.0.0)] | None. `InteractorServices.cs` already uses `TryAddSingleton(TimeProvider.System)` and the tests register their own clock first. [inferred] |
| Removed APIs | `EnableMessageDeduplication`, `EnableOutgoingTimestampIndex`, `MultipleHandlerBehavior`, `RestoreV5Defaults()`. [read] | We use none of them (a search of `src` and `tests` found none). [inferred] |
| Metrics | Meter name becomes `Wolverine`; instrument names go from dashed to dotted. [read] | Any dashboard or OpenTelemetry filter on the old names. `KungFood.ServiceDefaults` was not checked. |
| Kafka, MQTT, RabbitMQ, HTTP | Large changes. [read] | None. We use none of these transports, and the web edge uses MVC controllers, not Wolverine.Http. [inferred] |
| Mixed clusters | Every node must run 6.44 or later before the first 7.0 node. Nodes sharing a store must be on 6.67.1 or later first, because older 6.x drops the new columns at start-up. [read] | None. We run one instance. We are on 6.67.1 already. |

## 3. Message store schema and migrating a self-hosted install

**Changes** [read: [migration guide](https://wolverinefx.net/guide/migration)]:

- Two deduplication tables, `wolverine_deduplication_hashed` and `wolverine_deduplicated_responses`, are created by default, with cleanup jobs.
- A `timestamp` column on the inbox and outbox tables is always created, with an outbox timestamp index. `wolverine_nodes` gets a nullable `load_factor`.
- `completed_at` is added to lightweight saga tables. A `wolverine_saga_history` table appears only if a saga records history.
- New queue tables get a `queue_order` identity column. Existing tables keep their layout.
- Dead letter tables gain an `expires` column, because dead letter expiry is now on by default.
- The guide says pre-provisioned databases need `resources setup` or `db-apply` first.

`opts.RestoreV6Defaults()` restores most 6.x defaults. The guide calls it a temporary step. [read]

**How our install would migrate** [inferred]. We set `AutoBuildMessageStorageOnStartup = AutoCreate.None`, so the running app will not change the schema. The Migrator already calls `host.SetupMessageStoreAsync()` (`host.SetupResources()`) and then `GrantMessageStoreAccessAsync()`. After the package bump, the next Migrator run should apply the table and column additions. The grant step uses `ALL TABLES IN SCHEMA` and default privileges, so new tables should be readable by the app role. I did not run it. The check is a Migrator run against a database built by 6.67.1 and a diff of the `wolverine` schema. Take a backup first. The release notes say nothing about rolling the schema back, so the way back is the backup. [inferred]

Not found: a list of exact DDL statements per table. Not found: whether `SetupResources` handles the `queue_order` column on existing queue tables (the guide says existing tables keep their layout).

## 4. Code generation, and issue 252

**What changes.** The Production profile moves from Dynamic to Static, with `AssertAllPreGeneratedTypesExist` on. In Static mode nothing is generated at runtime and the types come from the application assembly. Development stays Dynamic, so an AppHost run still compiles on first use. Auto is discouraged by the docs. Pre-generate with `dotnet run -- codegen write`, which writes into `Internal/Generated/WolverineHandlers`. Set `ApplicationAssembly` carefully when handlers sit in a class library, because a mismatch fails host start-up. [read: [codegen guide](https://wolverinefx.net/guide/codegen), [issue 5523](https://github.com/JasperFx/wolverine/issues/5523)]

A Static assembly mismatch now fails at host start, not on the first message. [read: [changelog, Unreleased section](https://github.com/JasperFx/wolverine/blob/main/CHANGELOG.md), which does not say which version it ships in]

`WolverineFx` 7.0.2 depends on `JasperFx.SourceGenerator`. The guide says nothing about a generator that replaces the generated handler code. The AOT page credits it with registering commands and injected properties, and an open proposal (issue 2906) is only a design discussion. [read: search results from [AOT guide](https://wolverinefx.net/guide/aot) and [issue 2906](https://github.com/JasperFx/wolverine/issues/2906); I did not open them myself.] So "source-generated handlers" is not shipped as far as I can tell.

**Our setup** [inferred]. We set no `TypeLoadMode` (a search of `src` and `tests` found none), and `KungFood.Web` references `WolverineFx.RuntimeCompilation`. Today that gives Dynamic in every environment. Under 7.0 a Production start would fail until we pre-generate, or set Dynamic on purpose. Our handlers live in `KungFood.Interactors` and are found by `Discovery.IncludeAssembly`, which is the case the docs warn about. A source generator bug that skipped included assemblies (issue 2640) was fixed in 5.35.2, long before 6.67.1. [read: [issue 2640](https://github.com/JasperFx/wolverine/issues/2640)] We also use `AlwaysUseServiceLocationFor<T>` for internal adapters, which the docs do not discuss for Static mode; the generated code must still compile with it. [inferred, unchecked]

**Issue 252.** I found nothing in 7.0 or in 6.x after 6.67.1 that describes the API going quiet under the first concurrent burst.

- The closest match is [issue 5642](https://github.com/JasperFx/wolverine/issues/5642): with `TypeLoadMode.Dynamic`, a second message of the same type could get a handler with no chain, and the envelope was dead-lettered. That is an exception, not a hang. The fix (PR 5649) is in [6.65.0](https://github.com/JasperFx/wolverine/releases/tag/V6.65.0), per its notes ("a compiled handler gets its chain before it is published"), and was also in 7.0.0-alpha.3. We run 6.67.1, so we already have it. [read for 6.65.0; the PR page does not name a tag]
- The 6.x notes after 6.67.1 I read name: durable inbox fixes (6.68.3, 6.68.4, 7.0.2), a System.Text.Json denial-of-service fix (6.68.2), and code generation fixes for HTTP names and deduplication (6.68.0). None mention a stall on first requests. [read: [releases](https://github.com/JasperFx/wolverine/releases), [6.68.0](https://github.com/JasperFx/wolverine/releases/tag/V6.68.0)]
- The Unreleased changelog has an item about advisory lock connections that hung on shutdown. That is shutdown, not first requests. [read: [changelog](https://github.com/JasperFx/wolverine/blob/main/CHANGELOG.md)]
- The codegen guide says nothing about locking when the first request triggers compilation. It does say Roslyn compilation on first use can slow cold start. [read: [codegen guide](https://wolverinefx.net/guide/codegen)]

So: 7.0 Static mode would remove runtime compilation from a Production start. If 252 comes from many requests waiting on one slow Roslyn compile, that would end it. [inferred] If 252 comes from somewhere else (connection pool, the Npgsql data source, the message store), it would not. A cheap test that needs no upgrade: run `codegen write` on 6.67.1 and set `TypeLoadMode.Static`, and see whether the burst still stalls. The pre-generation command exists in 6.x too. [inferred; I read the docs for 7.0 only]

## 5. Is `TestMessageContext` still there?

Yes, with the same shape for what we use. On `main` the file `src/Wolverine/TestMessageContext.cs` declares `public class TestMessageContext : IMessageContext, IBroadcastToAllNodes`, with a parameterless constructor and `WhenInvokedMessageOf<T>(Func<T,bool>? match = null, Uri? destination = null, string? endpointName = null)` returning an expectation with `RespondWith<TResponse>(TResponse)`. [read: [source on main](https://github.com/JasperFx/wolverine/blob/main/src/Wolverine/TestMessageContext.cs)] That is `main`, not the 7.0.2 tag. [inferred] 7.0.2 is the same unless something moved in the last day.

The testing guide still describes it, with no 7.0 note, and still prefers tracked sessions. [read: [testing guide](https://wolverinefx.net/guide/testing)] The migration guide does not mention it. [read]

`tests/KungFood.Web.Tests/EdgeOnlySite.cs` uses `new TestMessageContext()`, `WhenInvokedMessageOf<ResolveCaller>(...).RespondWith(...)`, and registers it as `IMessageBus` in place of the real one. All of that matches the signatures above. [inferred] Risk: the class now implements more of `IMessageBus`/`IMessageContext` if those grew, but we only call it, we do not implement it. A compile and a run of `Test-Web` settles it.

## 6. Licence and support

- **Licence:** MIT, "Copyright (c) Jeremy D. Miller and Contributors". WolverineFx, WolverineFx.RDBMS and JasperFx are MIT in their nuspecs. No change. [read: [LICENSE](https://raw.githubusercontent.com/JasperFx/wolverine/main/LICENSE), [WolverineFx nuspec](https://api.nuget.org/v3-flatcontainer/wolverinefx/7.0.2/wolverinefx.nuspec), [JasperFx nuspec](https://api.nuget.org/v3-flatcontainer/jasperfx/3.24.1/jasperfx.nuspec)]
- **Support:** 7 is the current major. 6 gets P1 fixes only, and its end of life is six months after the 7.0 GA, with no date given. [read: [support policy](https://wolverinefx.net/introduction/support-policy)] 7.0 shipped on 11 December 2026, so that is about June 2027. [inferred] Paid JasperFx support plans exist, and cover older versions. [read: same page] 6.x kept shipping patches after 7.0.0 (6.68.2 to 6.68.4). [read: releases]

## Not found or not verified

- The tail of the migration guide (about 122,000 of 222,615 characters) was not read. I also did not read the full 7.0.0 release notes beyond the page summary, because the fetch returned a summary only.
- Whether the Roslyn pin comment's "5.0.0" claim about 6.67.1 is right: I did not read the 6.67.1 nuspec. I used the comment.
- Exact DDL for the schema changes, and a tested migration of a 6.67.1 database.
- Whether a 7.0 tracked-session change affects our tests: I did not read `tests/KungFood.Integration.Tests/Messaging/*`.
- What a Static-mode build looks like with our `AlwaysUseServiceLocationFor` and handlers in a class library. Nothing was run.
- Which release first contains the PR 5649 fix by tag: the search summary said 6.65.0 and the 6.65.0 notes list the wording, but the issue and PR pages do not name a tag.
- Any report matching issue 252 specifically. A search on GitHub issues with generic terms found none.
- Wolverine's own pages were fetched through a summarising tool, so wording and numbers there are a second reading. NuGet nuspecs and the source file were read the same way.

## Sources

- [Wolverine releases](https://github.com/JasperFx/wolverine/releases) and tags: [V7.0.0](https://github.com/JasperFx/wolverine/releases/tag/V7.0.0), [V6.68.0](https://github.com/JasperFx/wolverine/releases/tag/V6.68.0), [V6.65.0](https://github.com/JasperFx/wolverine/releases/tag/V6.65.0)
- [Migration guide](https://wolverinefx.net/guide/migration)
- [Code generation guide](https://wolverinefx.net/guide/codegen)
- [Testing guide](https://wolverinefx.net/guide/testing)
- [Support policy](https://wolverinefx.net/introduction/support-policy)
- [CHANGELOG.md, main](https://github.com/JasperFx/wolverine/blob/main/CHANGELOG.md)
- [TestMessageContext.cs, main](https://github.com/JasperFx/wolverine/blob/main/src/Wolverine/TestMessageContext.cs)
- Issues and PRs: [5642](https://github.com/JasperFx/wolverine/issues/5642), [PR 5649](https://github.com/JasperFx/wolverine/pull/5649), [5523](https://github.com/JasperFx/wolverine/issues/5523), [2640](https://github.com/JasperFx/wolverine/issues/2640), [2906](https://github.com/JasperFx/wolverine/issues/2906)
- [AOT guide](https://wolverinefx.net/guide/aot) (seen in search results only)
- [LICENSE](https://raw.githubusercontent.com/JasperFx/wolverine/main/LICENSE)
- NuGet flat-container: [WolverineFx versions](https://api.nuget.org/v3-flatcontainer/wolverinefx/index.json), nuspecs for WolverineFx, WolverineFx.EntityFrameworkCore, WolverineFx.Postgresql, WolverineFx.RDBMS, WolverineFx.RuntimeCompilation, JasperFx, JasperFx.RuntimeCompiler 6.0.0, Weasel.Postgresql 10.0.2 (all 7.0.2 or the version shown, under `api.nuget.org/v3-flatcontainer/<id>/<version>/<id>.nuspec`)
- Our files: `Directory.Packages.props`, `src/KungFood.Interactors/InteractorServices.cs`, `src/DataSources/KungFood.DataSources.Postgres/PostgresServices.cs`, `PostgresMessageStore.cs`, `src/KungFood.Migrator/Program.cs`, `tests/KungFood.Web.Tests/EdgeOnlySite.cs`, `tests/KungFood.Integration.Tests/UseCases/UseCaseSystem.cs`, `doc/decisions/0001-wolverine-for-messaging.md`
