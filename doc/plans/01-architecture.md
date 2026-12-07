# Architecture

Status: draft for review, 2026-12-06. Versions are from [research/04-tech-stack.md](../research/04-tech-stack.md); items that research could not verify are listed under Open questions.

## Stack

| Concern | Choice | Runner-up | Why |
|---|---|---|---|
| Runtime | .NET 11 (GA 2026-11-10, STS), C# 15 | n/a | Ground rule. C# 15 unions suit result and proposal types. |
| Database | PostgreSQL 18 | n/a | Ground rule. |
| ORM | EF Core 11 + Npgsql 11, raw SQL for search | Dapper for read models | EF 11 vector and hybrid search helpers are SQL Server only, so search queries are hand-written SQL. |
| Search | `tsvector` + `pg_trgm` + `unaccent` + `pgvector` (HNSW), fused with reciprocal rank fusion | ParadeDB `pg_search` | The chosen extensions exist on Neon, Azure and RDS. `pg_search` does not, and would tie us to self-managed Postgres. |
| Mediator and background jobs | Wolverine (MIT): in-process command and query bus, plus durable Postgres inbox and outbox for jobs | martinothamar/Mediator + a jobs table with `FOR UPDATE SKIP LOCKED` | One tool for dispatch, reliable background work, retries and scheduling. See [ADR 0001](../decisions/0001-wolverine-for-messaging.md). |
| Blob storage | Port with an S3-compatible adapter (local MinIO in dev) | Azure Blob adapter | Portable. |
| Images | Meziantou.Framework.Imaging (MIT, fully managed) behind an `IImageProcessor` port | NetVips | No native dependencies, decodes iPhone HEIC, encodes AVIF and WebP, targets .NET 11. Very new, so it sits behind a port. See [ADR 0002](../decisions/0002-managed-image-processing.md). |
| AI | `Microsoft.Extensions.AI` (`IChatClient`), official `Anthropic` SDK as default provider | OpenAI SDK | One abstraction, provider swap per household. |
| MCP | `ModelContextProtocol.AspNetCore` 2.x, stateless streamable HTTP | n/a | Official SDK. It is a resource server only. |
| Auth | ASP.NET Core Identity (passkeys, Google sign-in) + embedded OpenIddict as the OAuth 2.1 authorization server for MCP clients | Keycloak | Keeps one deployable. |
| Local orchestration | Aspire AppHost | n/a | Ground rule. One command starts everything the app needs. |
| Tests | TUnit, Aspire.Hosting.Testing, TUnit.Playwright, Reqnroll.TUnit | n/a | Ground rule. |

## Local environment: Aspire runs everything

Ground rule: Aspire orchestrates the whole system locally and for tests.

1. `KungFood.AppHost` is the single definition of the system: the web host, Postgres with its extensions, the blob store (MinIO), the Playwright fetch worker, and stand-ins for external services (a fake model provider, a fake Google Drive, a mail catcher).
2. `aspire run` is the only way to start the app locally. No README list of containers to start by hand, no docker compose file kept beside it.
3. Every resource the app talks to is declared in the AppHost and reached through Aspire service discovery and connection strings, never a hard-coded localhost port.
4. Integration and acceptance tests start the same AppHost through `Aspire.Hosting.Testing`, so tests run against the topology developers run. We do not maintain a second, test-only wiring with raw Testcontainers.
5. The AppHost has a test mode that swaps real external services for fakes and uses throwaway volumes, so a test run is hermetic and needs no API keys.
6. The Aspire dashboard is the place to read logs, traces and metrics. OpenTelemetry is wired from the first commit, including spans around model calls and import pipeline stages.
7. Coding agents use the same entry points: start with Aspire, read state from the dashboard and its MCP server rather than guessing at processes and ports.

Pure tests (the Kitchen engine, use-case specs with in-memory fakes) need no infrastructure and run without starting the AppHost, which keeps the red-green loop in seconds. They run from the same `dotnet test` invocation.

Production deployment is a separate decision. Aspire can generate deployment artefacts, but nothing in the design depends on that.

## Backend shape: hexagonal boundaries, vertical slices inside

You asked for my view on hexagonal versus vertical slice. They answer different questions, and we should use both.

1. **Hexagonal decides where dependencies point.** The core knows nothing about HTTP, Postgres, LLM vendors or Google. It talks to them through ports. This matters here more than usual because we have unusually many adapters on both sides: three ways in (web UI, HTTP API, MCP tools) and many ways out (Postgres, blob store, model providers, page fetchers, Drive, CalDAV).
2. **Vertical slices decide how the core is organised.** Instead of `Services/`, `Repositories/`, `Dtos/` folders, each use case is one folder holding its command or query, handler, validator and tests. A change to "import recipe from URL" touches one folder.

The mediator sits exactly where you put it: between transport and use case. The web endpoint, the MCP tool and the Blazor page all send the same `ImportRecipeFromUrl` command. That is the payoff. Handlers receive ports through ordinary dependency injection, as you described.

Wolverine is the bus. Three constraints keep it from leaking:

1. Transports call only `IMessageBus`. Handlers reach the outside world only through ports.
2. `Domain` and `Kitchen` never reference Wolverine. Only `Application` handlers and the host do.
3. Work that must survive a restart (imports, image variants, photo reads, embeddings, connector sync) is published through the durable outbox in the same transaction as the data change that caused it.

Rules, enforced by architecture tests:

1. `Domain` references nothing.
2. `Application` references `Domain` only. It defines ports as interfaces.
3. `Infrastructure` implements ports. Nothing references it except the host.
4. Transports contain no logic: map request to command, send, map result to response.
5. A slice may not call another slice's handler. Shared behaviour moves into the domain or a domain service.
6. Wolverine middleware handles cross-cutting concerns once: validation, authorisation by household, transaction, logging, AI budget.

### Solution layout

```
src/
  KungFood.Domain/            Recipe, Quantity, Food, Plan aggregates. Pure C#.
  KungFood.Kitchen/           Measurement engine: units, scaling, rounding. Pure C#, also runs in WebAssembly.
  KungFood.Application/
    Recipes/ImportFromUrl/    Command, handler, validator
    Recipes/ScaleRecipe/
    Planning/ProposeWeekPlan/
    Pantry/CapturePhoto/
    ...
    Ports/                    IRecipeStore, IBlobStore, IModelGateway, IPageFetcher, ...
  KungFood.Infrastructure/    Postgres, S3, model providers, fetchers, Drive, CalDAV
  KungFood.Contracts/         Request and response DTOs shared by API and WebAssembly client
  KungFood.Web/               Host: API endpoints, Blazor SSR pages, MCP endpoint, OAuth server
  KungFood.Web.Client/        WebAssembly islands
  KungFood.AppHost/           Aspire: the whole system, for local runs and tests
  KungFood.ServiceDefaults/   Telemetry, health checks, service discovery
tests/
  KungFood.Kitchen.Tests/     Golden tables and property tests
  KungFood.Specs/             Behaviour specs through the bus with fake ports
  KungFood.Integration.Tests/ Adapters against real Postgres and blob store, started by the AppHost
  KungFood.Acceptance/        Gherkin + Playwright against the AppHost-started app
  KungFood.Architecture.Tests/
```

A modular monolith, one deployable. Modules (Recipes, Import, Kitchen, Planning, Pantry, Shopping, Households, Integrations) are folders with enforced boundaries, not services.

## Frontend

### Recommendation: Blazor, behind a spike with a kill switch

I recommend a Blazor Web App: static server rendering for read pages, WebAssembly islands for the editor, cook mode and shopping list. I am pushing back on one part of the idea, so here is the honest trade.

For Blazor:

1. **The measurement engine runs in the browser unchanged.** `KungFood.Kitchen` compiles to WebAssembly, so scaling and unit switching are instant and work offline in cook mode, with one implementation and one test suite. In a TypeScript front end we would either round-trip to the server for every scale change or write and test the engine twice.
2. One language, shared contracts, shared validation.
3. Server-rendered read pages are fast and need no client framework.

Against Blazor:

1. Offline, service worker, camera, share target and drag-and-drop all need hand-written JavaScript anyway.
2. WebAssembly download size on first load of an island.
3. The headless component ecosystem is young.

The three hardest screens decide it. Phase 0 includes a one to two week spike that builds them for real: the drag-and-drop grouped ingredient editor, cook mode offline on an iPhone, and a measured WebAssembly payload. Kill criteria are written before the spike starts. If it fails, the fallback is Angular, with Vue as the second choice, on the same HTTP API. Nothing in the backend changes because the API and contracts are already the boundary.

Why Angular first: its first-party CDK gives unstyled drag-and-drop, overlays and focus management, which suits "our own look, no widget library"; its service worker package covers the offline PWA; and its dependency injection and strict TypeScript are familiar ground for a .NET codebase. Vue is lighter and simpler, but more of that kit comes from third parties.

In either fallback the Kitchen engine does not have to be rewritten in TypeScript. It can be compiled to WebAssembly on its own and called from JavaScript through `JSExport`, or scaling can be done by the API. Which one is a decision for that moment.

### UI layer

No widget library. Tailwind CSS v4 with our own component set, using BlazorBlueprint.Primitives (headless, Apache-2.0) for the behaviour that is hard to get right: dialogs, popovers, comboboxes, focus management. MudBlazor, Radzen and Blazorise all impose a look that fights the design directions in [07](07-ux-design.md).

### Frontend architecture

1. **Three tiers.** `Ui/` (design-system primitives: Button, Field, Sheet, no domain knowledge), `Features/<Feature>/` (RecipeEditor, CookMode, WeekPlan), `Pages/` (routing and layout only).
2. **Feature folders mirror backend slices** so one feature reads top to bottom across the stack.
3. **Server-rendered pages send queries through the bus directly.** Interactive islands call the HTTP API through typed clients built on `KungFood.Contracts`.
4. **State lives in a per-feature store**, not in components. Components render state and raise intents.
5. **Layout is container-driven.** Components respond to the space they are given, so the same ingredient panel works in a phone tab and a desktop column.
6. **Design tokens** (colour, type, spacing, radius) are CSS variables, so theme and dark mode are data.

## Testing: behaviour, not code

1. **Specs are written against use cases.** A spec sends a command through the bus with in-memory fakes for ports and asserts on results and on what the fakes observed. Names read as behaviour: `Scaling_a_recipe_by_two_shows_one_tablespoon_instead_of_six_teaspoons`. Refactoring a handler's internals breaks no spec.
2. **No tests of private methods or of mocks talking to mocks.** If a class has no observable behaviour through a use case or the domain API, it has no test of its own.
3. **The Kitchen engine is the exception by design**: it is a pure library with a large public surface, tested with golden tables and property tests.
4. **Adapters get contract tests** against the real thing (Postgres and the blob store started by the Aspire AppHost, recorded HTTP fixtures for recipe pages).
5. **Acceptance specs in Gherkin are few** and cover journeys: import a recipe, plan a week, cook from a phone. The Given/When/Then scenarios in each plan document seed these.
6. **Red, green, refactor.** The failing spec is written first and committed with the change.
7. **AI behaviour is tested with recorded fixtures** for determinism, plus a small evaluation set (real recipe pages, real pantry photos) run on demand to measure extraction quality when a prompt or model changes.

## Agent context

The goal is that an agent can find what it needs without loading everything.

1. `CLAUDE.md` at the root stays under about 60 lines: what the project is, commands, the hard rules, and a map of where to look.
2. `doc/architecture/` holds the living diagram and one short page per module, updated in the same change that alters the module.
3. `doc/plans/` holds intent. `doc/research/` holds evidence. `doc/decisions/` holds ADRs, one decision per file.
4. Each module folder gets a short `README.md` covering its purpose, ports and invariants, so context loads with the code being edited.
5. A glossary (`doc/GLOSSARY.md`) fixes the vocabulary: household, eater, food, ingredient line, proposal, cook log.
6. **Model use rule:** research, bulk reading, drafting from a clear brief and mechanical edits go to cheaper models as sub-agents. The expensive model does architecture, synthesis and review.

## Open questions

0. Wolverine on .NET 11 is unconfirmed: its NuGet page listed net9 and net10 only on 2026-12-06, with 7.0 at release candidate. Phase 0 checks it with EF Core 11 transactional middleware under the AppHost, driven from a TUnit test. If it fails, use the runner-up.
0. `Aspire.Hosting.Testing` with TUnit, and AppHost start-up time per test session, need a check in Phase 0. Aspire ships breaking majors often; pin the version and upgrade deliberately.
1. bUnit's depth of TUnit support was not verified. If weak, component tests run through Playwright instead.
2. Meziantou.Framework.Imaging is young (first seen at 1.2.x, late 2026). Phase 0 checks it on real iPhone HEIC photos, AVIF encode time and resource limits on hostile input. NetVips is the fallback.
3. OpenIddict has no built-in Client ID Metadata Document support; we would write it. This is security-critical code against a moving spec. See [05](05-ai-mcp-and-planning.md).
4. Hosting target (Azure, Fly, a home server) is undecided and affects which Postgres extensions are available.
