# Architecture

Status: draft for review, 2026-12-06. Versions are from [research/04-tech-stack.md](../research/04-tech-stack.md); items that research could not verify are listed under Open questions.

## Stack

| Concern | Choice | Runner-up | Why |
|---|---|---|---|
| Runtime | .NET 11 (GA 2026-11-10, STS), C# 15 | n/a | Ground rule. C# 15 unions suit result and proposal types. |
| Database | PostgreSQL 18 | n/a | Ground rule. |
| ORM | EF Core 11 + Npgsql 11, raw SQL for search | Dapper for read models | EF 11 vector and hybrid search helpers are SQL Server only, so search queries are hand-written SQL. |
| Search | `tsvector` + `pg_trgm` + `unaccent` + `pgvector` (HNSW), fused with reciprocal rank fusion | ParadeDB `pg_search` | The chosen extensions exist on Neon, Azure and RDS. `pg_search` does not, and would tie us to self-managed Postgres. |
| Mediator | martinothamar/Mediator 3 (MIT, source generated) | Hand-rolled | MediatR is commercial from v13. |
| Background jobs | `BackgroundService` + a jobs table with `FOR UPDATE SKIP LOCKED` | Quartz | No extra infrastructure. TickerQ and Hangfire carry licence or weight we do not need. |
| Blob storage | Port with an S3-compatible adapter (local MinIO in dev) | Azure Blob adapter | Portable. |
| Images | NetVips | Magick.NET | ImageSharp now requires a licence key. |
| AI | `Microsoft.Extensions.AI` (`IChatClient`), official `Anthropic` SDK as default provider | OpenAI SDK | One abstraction, provider swap per household. |
| MCP | `ModelContextProtocol.AspNetCore` 2.x, stateless streamable HTTP | n/a | Official SDK. It is a resource server only. |
| Auth | ASP.NET Core Identity (passkeys, Google sign-in) + embedded OpenIddict as the OAuth 2.1 authorization server for MCP clients | Keycloak | Keeps one deployable. |
| Dev orchestration | Aspire, dev and test only | docker compose | Fast-moving majors, so it stays out of production. |
| Tests | TUnit, Testcontainers, TUnit.Playwright, Reqnroll.TUnit | n/a | Ground rule. |

## Backend shape: hexagonal boundaries, vertical slices inside

You asked for my view on hexagonal versus vertical slice. They answer different questions, and we should use both.

1. **Hexagonal decides where dependencies point.** The core knows nothing about HTTP, Postgres, LLM vendors or Google. It talks to them through ports. This matters here more than usual because we have unusually many adapters on both sides: three ways in (web UI, HTTP API, MCP tools) and many ways out (Postgres, blob store, model providers, page fetchers, Drive, CalDAV).
2. **Vertical slices decide how the core is organised.** Instead of `Services/`, `Repositories/`, `Dtos/` folders, each use case is one folder holding its command or query, handler, validator and tests. A change to "import recipe from URL" touches one folder.

The mediator sits exactly where you put it: between transport and use case. The web endpoint, the MCP tool and the Blazor page all send the same `ImportRecipeFromUrl` command. That is the payoff. Handlers receive ports through ordinary constructor injection, as you described.

Rules, enforced by architecture tests:

1. `Domain` references nothing.
2. `Application` references `Domain` only. It defines ports as interfaces.
3. `Infrastructure` implements ports. Nothing references it except the host.
4. Transports contain no logic: map request to command, send, map result to response.
5. A slice may not call another slice's handler. Shared behaviour moves into the domain or a domain service.
6. Pipeline behaviours handle cross-cutting concerns once: validation, authorisation by household, transaction, logging, AI budget.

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
  KungFood.AppHost/           Aspire, dev only
tests/
  KungFood.Kitchen.Tests/     Golden tables and property tests
  KungFood.Specs/             Behaviour specs through the mediator with fake ports
  KungFood.Integration.Tests/ Real Postgres via Testcontainers
  KungFood.Acceptance/        Gherkin + Playwright against the running app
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

The three hardest screens decide it. Phase 0 includes a one to two week spike that builds them for real: the drag-and-drop grouped ingredient editor, cook mode offline on an iPhone, and a measured WebAssembly payload. Kill criteria are written before the spike starts. If it fails, the fallback is SvelteKit on the same HTTP API, and nothing in the backend changes because the API and contracts are already the boundary.

### UI layer

No widget library. Tailwind CSS v4 with our own component set, using BlazorBlueprint.Primitives (headless, Apache-2.0) for the behaviour that is hard to get right: dialogs, popovers, comboboxes, focus management. MudBlazor, Radzen and Blazorise all impose a look that fights the design directions in [07](07-ux-design.md).

### Frontend architecture

1. **Three tiers.** `Ui/` (design-system primitives: Button, Field, Sheet, no domain knowledge), `Features/<Feature>/` (RecipeEditor, CookMode, WeekPlan), `Pages/` (routing and layout only).
2. **Feature folders mirror backend slices** so one feature reads top to bottom across the stack.
3. **Server-rendered pages send queries through the mediator directly.** Interactive islands call the HTTP API through typed clients built on `KungFood.Contracts`.
4. **State lives in a per-feature store**, not in components. Components render state and raise intents.
5. **Layout is container-driven.** Components respond to the space they are given, so the same ingredient panel works in a phone tab and a desktop column.
6. **Design tokens** (colour, type, spacing, radius) are CSS variables, so theme and dark mode are data.

## Testing: behaviour, not code

1. **Specs are written against use cases.** A spec sends a command through the mediator with in-memory fakes for ports and asserts on results and on what the fakes observed. Names read as behaviour: `Scaling_a_recipe_by_two_shows_one_tablespoon_instead_of_six_teaspoons`. Refactoring a handler's internals breaks no spec.
2. **No tests of private methods or of mocks talking to mocks.** If a class has no observable behaviour through a use case or the domain API, it has no test of its own.
3. **The Kitchen engine is the exception by design**: it is a pure library with a large public surface, tested with golden tables and property tests.
4. **Adapters get contract tests** against the real thing (Postgres in a container, recorded HTTP fixtures for recipe pages).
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

1. bUnit's depth of TUnit support was not verified. If weak, component tests run through Playwright instead.
2. NetVips licence and AVIF support need a direct check.
3. OpenIddict has no built-in Client ID Metadata Document support; we would write it. This is security-critical code against a moving spec. See [05](05-ai-mcp-and-planning.md).
4. Hosting target (Azure, Fly, a home server) is undecided and affects which Postgres extensions are available.
