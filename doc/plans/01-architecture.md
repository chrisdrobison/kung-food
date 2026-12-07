# Architecture

Status: draft for review, 2026-12-06. Versions are from [research/04-tech-stack.md](../research/04-tech-stack.md); items that research could not verify are listed under Open questions.

## Stack

| Concern | Choice | Runner-up | Why |
|---|---|---|---|
| Runtime | .NET 11 (GA 2026-11-10, STS), C# 15 | n/a | Ground rule. C# 15 unions suit result and proposal types. |
| Async | Runtime async, on for every project (`runtime-async=on` in `Directory.Build.props`) | Compiler state machines: set `<UseRuntimeAsync>false</UseRuntimeAsync>` in a project | Cleaner live stack traces and lower overhead. The .NET 11 libraries are built this way. |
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

1. **Hexagonal decides where dependencies point.** The core knows nothing about HTTP, Postgres, LLM vendors or Google. It talks to them through ports. This matters here more than usual because we have unusually many adapters on both sides: three ways in (HTTP API for the web app, MCP tools, background jobs) and many ways out (Postgres, blob store, model providers, page fetchers, Drive, CalDAV).
2. **Vertical slices decide how the core is organised.** Instead of `Services/`, `Repositories/`, `Dtos/` folders, each use case is one folder holding its command or query, handler, validator and tests. A change to "import recipe from URL" touches one folder.

The mediator sits exactly where you put it: between transport and use case. The web endpoint, the MCP tool and a background job all send the same `ImportRecipeFromUrl` command. That is the payoff. Handlers receive ports through ordinary dependency injection, as you described.

Wolverine is the bus. Three constraints keep it from leaking:

1. Transports call only `IMessageBus`. Handlers reach the outside world only through ports.
2. `Domain` and `Kitchen` never reference Wolverine. Only `Application` handlers and the host do.
3. Work that must survive a restart (imports, image variants, photo reads, embeddings, connector sync) is published through the durable outbox in the same transaction as the data change that caused it.

Rules, enforced by architecture tests:

1. `Domain` references `Kitchen` only. `Kitchen` references nothing.
2. `Application` references `Domain`, `Kitchen` and `Contracts`. It defines ports as interfaces.
3. `Infrastructure` implements ports. Nothing references it except the host.
4. Transports contain no logic: map request to command, send, map result to response.
5. A slice may not call another slice's handler. Shared behaviour moves into the domain or a domain service.
6. Wolverine middleware handles cross-cutting concerns once: validation, authorisation by household, transaction, logging, AI budget.

### Solution layout

```
src/
  KungFood.Domain/            Recipe, Quantity, Food, Plan aggregates. Pure C#.
  KungFood.Kitchen/           Measurement engine: units, scaling, rounding. Pure C#. Authority for the TypeScript port.
  KungFood.Application/
    Recipes/ImportFromUrl/    Command, handler, validator
    Recipes/ScaleRecipe/
    Planning/ProposeWeekPlan/
    Pantry/CapturePhoto/
    ...
    Ports/                    IRecipeStore, IBlobStore, IModelGateway, IPageFetcher, ...
  KungFood.Infrastructure/    Postgres (EF Core context and migrations), S3, model providers, fetchers, Drive, CalDAV
  KungFood.Migrator/          Console app that applies pending EF Core migrations and exits
  KungFood.Contracts/         Request and response DTOs; source of the OpenAPI document
  KungFood.Web/               Host: HTTP API, MCP endpoint, OAuth server, public share pages
  web/                        Vue app (Vite, Nuxt UI, PWA) with the TypeScript Kitchen port
  fixtures/kitchen/           Golden tables shared by the C# and TypeScript engines
  KungFood.AppHost/           Aspire: the whole system, for local runs and tests
  KungFood.ServiceDefaults/   Telemetry, health checks, service discovery
tests/
  KungFood.Kitchen.Tests/     Golden tables and property tests
  KungFood.Specs/             Behaviour specs through the bus with fake ports
  KungFood.Integration.Tests/ Adapters against real Postgres and blob store, started by the AppHost
  KungFood.Acceptance/        Gherkin + Playwright against the AppHost-started app
  KungFood.Architecture.Tests/
```

Allowed project references:

| Project | May reference |
|---|---|
| Kitchen | nothing |
| Domain | Kitchen |
| Contracts | nothing |
| Application | Domain, Kitchen, Contracts |
| Infrastructure | Application, Domain, Kitchen |
| ServiceDefaults | nothing |
| Migrator | Infrastructure, ServiceDefaults |
| Web | Application, Infrastructure, Contracts, ServiceDefaults |
| AppHost | nothing |

The architecture tests read the csproj files and fail on any other reference. They also fail if `Domain` or `Kitchen` resolve, directly or transitively, any Wolverine, EF Core, Npgsql, ASP.NET Core or Aspire package, and if a project under `src/` has no rule.

The AppHost is a plain `Microsoft.NET.Sdk` project (`Aspire.AppHost.Sdk` is obsolete in Aspire 17) with the packages `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet` and `Aspire.Hosting.PostgreSQL`. It has no project references. It adds the API by path: `builder.AddDotnetProject("api", "../KungFood.Web/KungFood.Web.csproj")`, with an explicit `WithHttpEndpoint()` because a path-added project has no launch profile.

Postgres runs the `pgvector/pgvector:pg18` image. The first EF Core migration, in `KungFood.Infrastructure`, installs `pg_trgm`, `unaccent`, `citext` and `vector` in the `kungfood` database. The AppHost runs `KungFood.Migrator` once the database is ready, and the API waits for it to finish successfully before it starts, so no schema is created by hand or at request time. Running it again on an up-to-date database applies nothing. The same step creates Wolverine's message storage tables in the `wolverine` schema. The API registers Wolverine through `AddMessaging` in `KungFood.Infrastructure`, never creates those tables, and fails to start if they are missing. The connection string reaches the API only through Aspire, and the Postgres health check is part of `/health`.

Test projects that exist so far: `KungFood.Architecture.Tests`, `KungFood.Integration.Tests`, `KungFood.Kitchen.Tests`, `KungFood.Web.Tests` and `KungFood.Specs`. Each other test project is created by the slice that adds its first test, because an empty test project fails `dotnet test`.

`KungFood.Specs` references Application only and hosts Wolverine in-process in mediator-only mode (no persistence, no transports), discovering the real handlers. It must not reference Infrastructure, EF Core, Npgsql or Aspire; the architecture tests enforce this. The first command in a process pays about one second of handler compilation, and later specs take 15 to 30 milliseconds.

A modular monolith, one deployable. Modules (Recipes, Import, Kitchen, Planning, Pantry, Shopping, Households, Integrations) are folders with enforced boundaries, not services.

## Frontend

Decided 2026-12-06: Vue. See [ADR 0003](../decisions/0003-vue-frontend.md) and the [spike results](../research/09-frontend-spike-results.md).

| Concern | Choice |
|---|---|
| Framework | Vue 3.5 (stable, not Vapor), TypeScript strict, plain Vite single-page app. Not Nuxt: we have our own API and do not need its server. |
| UI library | Nuxt UI 4 (MIT, Tailwind CSS v4), themed with the tokens in [07](07-ux-design.md) |
| Routing and state | vue-router, Pinia |
| Offline | vite-plugin-pwa (Workbox) |
| Drag and drop | vue-draggable-plus (SortableJS), with our own keyboard moves |
| API client | Generated from the API's OpenAPI document. No hand-written request types. |
| Tests | Vitest for stores and the TypeScript Kitchen port, component tests through Playwright |

The app lives in `src/web/` (npm, committed lockfile). Feature code sits in `src/features/` and `src/pages/`. Nuxt UI is imported only in `src/ui/`, where we wrap it; ESLint fails any import of `@nuxt/ui` elsewhere, and Nuxt UI's component auto-import is switched off for our own files, so `<UButton>` in a feature template is a lint error too. `npm run lint:rule-check` proves the rule still fires.

**Icons are bundled, never fetched.** The app makes no request to an icon service and works offline. Nuxt UI's Vite plugin bundles the icons listed in `src/ui/icons.ts` plus its own default icons (chevrons, check, close, loading and so on), read from the installed package at build time, so an upgrade brings its new defaults along. The data comes from `@iconify-json/lucide`, and only the listed icons ship, not the whole set. Nuxt UI renders through `@iconify/vue`; `vite.config.ts` aliases that to the offline build (`src/ui/iconifyOffline.ts`), which has no code to call an API, so a missing icon renders nothing instead of triggering a request. Feature code never names a collection or imports Iconify (ESLint fails `@iconify/*` and `@iconify-json/*` outside `src/ui/`). It uses `AppIcon`, or the `icon` prop on our wrappers, whose type is the list in `icons.ts`, so an unknown name is a type error.

To add an icon, add `'lucide:<name>'` to `appIcons` in `src/ui/icons.ts`. A name that is not in the Lucide set fails the build.

`npm run build` runs `scripts/verify-icons.mjs` and the type check first. The script fails the build if a name in `icons.ts` is not in the collection, if a Nuxt UI default icon is not bundled, or if any `lucide:` or `i-lucide-` name in `src/` is not bundled. `npm run check:icons` proves each of those fails on bad input and, after a build, that `dist/` names no icon service and holds no Iconify loader code. It cannot catch icon names built at run time, names from other collections used in strings (only `lucide` is scanned), or icons that only a particular Nuxt UI component asks for outside its default set.

### Wrappers

The wrappers in `src/web/src/ui/` are `AppButton`, `AppField`, `AppSegmentedControl`, `AppChip`, `AppTabs` and `AppSheet` (plus `AppIcon`, `AppAccordion` and `AppRoot`). Each wraps one Nuxt UI component: Button, FormField with Input, RadioGroup, Badge, Tabs and Slideover (a bottom sheet). Slideover is used rather than Drawer because Drawer's underlying library blocks auto-focus, so keyboard focus stayed behind the overlay.

A wrapper exposes only the props, events and slots the app needs now, with its own types (for example `AppButton` takes `variant: 'primary' | 'secondary' | 'quiet'`, not Nuxt UI's colour and variant pair). It never re-exports Nuxt UI's prop surface. Need something new? Add it to the wrapper, with a test.

To add a wrapper:

1. Create `src/ui/App<Name>.vue`, import the Nuxt UI component by path, and give it a small typed API. Icons use `AppIconName`.
2. Make it at least 44 px high and wide if it is interactive (`min-h-11 min-w-11`).
3. Style with theme tokens and Tailwind utilities, never hex values. Do not set a focus style; the shared ring in `theme.css` covers it.
4. Add a `*.test.ts` beside it that checks behaviour through the rendered DOM (roles, labels, attributes, emitted `v-model` updates).
5. Add it to the gallery at `/ui` (`src/pages/UiGalleryPage.vue`). The route exists only in the dev server (`import.meta.env.DEV`), so the production bundle has neither the page nor the route.

`AppField` puts `data-testid` on the `<input>` itself and nowhere else, which closes known gap 6 below for text fields. `npm run test` runs Vitest with `@vue/test-utils` in jsdom. jsdom has no layout, so touch-target sizes and focus-ring visibility are checked in a real browser (automated in issue 67).

### What this changes on the backend

1. `KungFood.Web` becomes an API host: HTTP API, MCP endpoint, OAuth server. It serves the built Vue app from its web root in production. Any path that is not a file, an endpoint or under `/api` gets `index.html`, so deep links reach the router. Unknown `/api/*` paths return 404. `dotnet publish` runs `npm ci` and `npm run build` in `src/web` and publishes the output as `wwwroot`; a plain `dotnet build` never runs npm.
2. `KungFood.Contracts` stays as the request and response types the OpenAPI document is generated from.
3. Public share pages (a shared recipe or cookbook) are rendered by the API host as plain HTML with link-preview metadata, so they work without JavaScript and unfurl in messages. Everything behind sign-in is the Vue app.
4. Under Aspire, the AppHost starts the Vite dev server (resource `web`) alongside the API, so `aspire run` still starts everything. Aspire gives Vite its port and the API address; Vite proxies `/api` to that address, so the browser stays on one origin and the app calls relative `/api/...` URLs.

### The Kitchen engine in the browser

Cook mode must scale and convert offline, so the engine has to run in the browser. Choosing Vue gives up running the C# engine there unchanged.

Decision: the C# `KungFood.Kitchen` is the authority, and a TypeScript port lives in the web app. Both are held to the same golden tables and the same generated property-test cases, kept as shared fixture files that both test suites read. A change to rounding behaviour is a change to the fixtures first.

The spike is evidence this works: three independent implementations (C#, and TypeScript twice) matched all 66 golden rows.

Rejected: compiling the C# engine to WebAssembly for the browser. It would bring back most of the 1.9 MB download that was Blazor's one failure.

### Known gaps to build ourselves

From the [Vue library research](../research/08-ui-libraries-vue.md) and the spike:

1. Keyboard and screen-reader reordering for nested lists. No library in any of the three ecosystems provides it.
2. The week planner grid.
3. Camera capture and image crop.
4. The offline write queue and sync.
5. Icons must be bundled. Nuxt UI fetches icons from an outside service at runtime by default, which breaks offline; the icon set is registered locally and the remote provider is disabled.
6. Nuxt UI inputs do not forward test hooks to the inner input. Wrap them once in our own field components.

### Frontend architecture

1. **Three tiers.** `ui/` (our wrappers over Nuxt UI plus our own primitives, no domain knowledge), `features/<feature>/` (recipe-editor, cook-mode, week-plan), `pages/` (routing and layout only).
2. **Feature folders mirror backend slices** so one feature reads top to bottom across the stack.
3. **Feature code never imports Nuxt UI directly**, only our `ui/` wrappers, so the library can be upgraded or replaced in one place.
4. **State lives in a per-feature Pinia store**, not in components. Components render state and raise intents.
5. **Layout is container-driven.** Components respond to the space they are given, so the same ingredient panel works in a phone tab and a desktop column.
6. **Design tokens** (colour, type, spacing, radius) are CSS variables, so theme and dark mode are data.

## Testing: behaviour, not code

1. **Specs are written against use cases.** A spec sends a command through the bus with in-memory fakes for ports and asserts on results and on what the fakes observed. Names read as behaviour: `Scaling_a_recipe_by_two_shows_one_tablespoon_instead_of_six_teaspoons`. Refactoring a handler's internals breaks no spec. Specs run with `dotnet test --project tests/KungFood.Specs` and need no Docker. See `tests/KungFood.Specs/README.md`.
2. **No tests of private methods or of mocks talking to mocks.** If a class has no observable behaviour through a use case or the domain API, it has no test of its own.
3. **The Kitchen engine is the exception by design**: it is a pure library with a large public surface, tested with golden tables and property tests.
4. **Adapters get contract tests** against the real thing (Postgres and the blob store, started once per test session by the Aspire AppHost through `Aspire.Hosting.Testing`, recorded HTTP fixtures for recipe pages).
5. **Acceptance specs in Gherkin are few** and cover journeys: import a recipe, plan a week, cook from a phone. The Given/When/Then scenarios in each plan document seed these.
6. **Red, green, refactor.** The failing spec is written first and committed with the change.
7. **AI behaviour is tested with recorded fixtures** for determinism, plus a small evaluation set (real recipe pages, real pantry photos) run on demand to measure extraction quality when a prompt or model changes.

## Continuous integration

`.github/workflows/ci.yml` runs on every pull request and on pushes to `main`. A newer run on the same ref cancels the older one, and the workflow has read-only access to the repository. Each tier is its own job, so each shows as its own check on the pull request:

| Job | Runs |
|---|---|
| Build | `dotnet restore` and `dotnet build` of the whole solution (warnings are errors) |
| Architecture tests | `tests/KungFood.Architecture.Tests` |
| Kitchen tests | `tests/KungFood.Kitchen.Tests` |
| Specs | `tests/KungFood.Specs` |
| Web host tests | `tests/KungFood.Web.Tests` |
| Integration tests | `tests/KungFood.Integration.Tests`, which starts the AppHost: Postgres in Docker plus the Vite dev server, so the job sets up Node and runs `npm ci` first |
| Web checks | in `src/web`: `npm ci`, `lint`, `lint:rule-check`, `typecheck`, `build`, `check:tokens`, `check:icons` |

Each test job builds for itself, so a failing tier never hides behind another. When a test fails, TUnit writes the failing test names and messages to the job summary, and the job uploads its TRX and HTML reports as an artifact. The SDK version comes from `global.json`, Node is 26, and NuGet and npm downloads are cached. Branch protection is a repository setting and is not part of the workflow.

## Agent context

The goal is that an agent can find what it needs without loading everything.

1. `CLAUDE.md` at the root stays under about 60 lines: what the project is, commands, the hard rules, and a map of where to look.
2. `doc/architecture/` holds the living diagram and one short page per module, updated in the same change that alters the module.
3. `doc/plans/` holds intent. `doc/research/` holds evidence. `doc/decisions/` holds ADRs, one decision per file.
4. Each module folder gets a short `README.md` covering its purpose, ports and invariants, so context loads with the code being edited.
5. A glossary (`doc/GLOSSARY.md`) fixes the vocabulary: household, eater, food, ingredient line, proposal, cook log.
6. **Model use rule:** research, bulk reading, drafting from a clear brief and mechanical edits go to cheaper models as sub-agents. The expensive model does architecture, synthesis and review.

## Open questions

0. Wolverine on .NET 11: checked on 2026-12-07 and it works. 6.67.1 (net10.0 assets) runs on net11.0 with EF Core 11, transactional middleware and the durable Postgres outbox. Remaining work: pre-generated handler code to avoid the Roslyn cost on the first command, and a move to 7.0 once it is stable. See [ADR 0001](../decisions/0001-wolverine-for-messaging.md).
0. `Aspire.Hosting.Testing` with TUnit works: one AppHost is shared per test session, and it takes about 12 seconds to become healthy on one Apple silicon laptop (measured 2026-12-07). Aspire ships breaking majors often; pin the version and upgrade deliberately.
2. Meziantou.Framework.Imaging is young (first seen at 1.2.x, late 2026). Phase 0 checks it on real iPhone HEIC photos, AVIF encode time and resource limits on hostile input. NetVips is the fallback.
3. OpenIddict has no built-in Client ID Metadata Document support; we would write it. This is security-critical code against a moving spec. See [05](05-ai-mcp-and-planning.md).
4. Hosting target (Azure, Fly, a home server) is undecided and affects which Postgres extensions are available.
