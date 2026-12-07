# 04 - Tech stack research (as of 2026-12-06)

Method: web search plus primary pages (Microsoft Learn, NuGet, GitHub releases, vendor docs). Version numbers below were read from those pages on 2026-12-06 unless marked.

Legend: **[V]** verified from a primary page in this session. **[S]** secondary source (blog, news, search snippet). **[U]** unverified: from memory or inference, check before relying on it.

---

## Summary of recommendations

| # | Decision | Recommendation | Runner-up |
|---|----------|----------------|-----------|
| 1 | Platform | .NET 11 / C# 15 / ASP.NET Core 11 / EF Core 11 + Npgsql 11; Aspire for dev and test orchestration only | .NET 10 LTS (only if an ecosystem package blocks) |
| 2 | Frontend | Blazor Web App (static SSR shell + WebAssembly-interactive islands), with a hand-written JS service worker and small TS interop modules, behind a 1-2 week spike gate | SvelteKit or React + Vite PWA against the same API |
| 3 | UI kit | Tailwind CSS v4 + own components + BlazorBlueprint.Primitives (headless) for hard widgets | FluentUI Blazor v5 |
| 4 | Mediator | martinothamar/Mediator (source-generated, MIT) inside vertical slices with ports/adapters | Hand-rolled ~100-line mediator |
| 5 | Tests | TUnit + TUnit.AspNetCore + Testcontainers + TUnit.Playwright; Reqnroll.TUnit for BDD acceptance specs | TUnit with plain Given/When/Then method naming |
| 6 | Postgres | PG 18; tsvector + pg_trgm + unaccent + pgvector (HNSW), RRF in SQL; no BM25 extension at first; jobs via BackgroundService + SKIP LOCKED | pg_textsearch (BM25) later; Hangfire.PostgreSql for jobs |
| 7 | AI/MCP | Official `Anthropic` NuGet via `IChatClient` (Microsoft.Extensions.AI); official `ModelContextProtocol.AspNetCore` 2.x | OpenAI SDK behind the same `IChatClient` port |
| 8 | Auth | ASP.NET Core Identity (passkeys, Google) as user store and login UI + OpenIddict as embedded OAuth 2.1 AS, with a small custom CIMD/DCR layer | Keycloak as separate IdP |

---

## 1. Platform: .NET 11, C# 15, ASP.NET Core 11, EF Core 11, Aspire

### .NET 11 status
- GA on **2026-11-10**. [V] https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-11/overview (page dated 2026-11-10, updated 2026-12-01); InfoQ https://infoq.com/news/2026/11/dotnet-11-release [S]
- Support: **STS, 24 months** (so roughly to Nov 2028). [S] (secondary reports; the Learn overview page does not state the term). .NET 10 is the current LTS. [S]
- Runtime: Runtime Async (runtime-native async, no preview flag needed for net11.0 projects), updated minimum CPU instruction-set requirements, Zstandard compression, OpenTelemetry metrics for MemoryCache. [V]
- SDK: `dotnet test` improvements, `dotnet watch` Aspire integration and crash recovery, NativeAOT CLI on by default. [V]

### C# 15 features relevant to us [V] https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-15
- **Union types** (`union` keyword, exhaustive switch). Good fit for domain results (e.g. `ImportResult = Parsed | NeedsReview | Failed`) and command outcomes. System.Text.Json and Minimal APIs serialize them in bodies, but they are not bindable from route/query/form. [V]
- **Closed hierarchies**: exhaustive matching on sealed-style hierarchies (ingredient line variants, step types).
- **Collection expression arguments**, **extension indexers**, **labeled break/continue**: minor quality of life.
- Memory-safety work is still preview. [S]

### ASP.NET Core 11 notable items [V] https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-11
- **OpenAPI**: built-in `Microsoft.AspNetCore.OpenApi` 11.0.0 (stable, 2026-11-10) [V NuGet]. Default is **OpenAPI 3.2**; 3.1 selectable; `[Obsolete]` maps to deprecated; binary response mapping; SSE `itemSchema`. No Swashbuckle needed.
- **Identity/passkeys**: `TimeProvider` used throughout Identity (testable time); passkey display names inferred from AAGUID (Google Password Manager, iCloud Keychain, Windows Hello, 1Password, Bitwarden). Passkey support itself arrived in .NET 10 [U: from memory, confirm in .NET 10 docs].
- **Validation**: async validation (`AsyncValidationAttribute`, `IAsyncValidatableObject`) for Minimal APIs and Blazor forms; validation localization; `[ShortCircuit]`.
- **Auth**: unified authorization metadata across MVC, SignalR, Blazor; circuit auth refresh; SignalR auth refresh.
- Zstandard response compression on by default; `mcpserver` project template ships with the SDK. [V]
- Blazor items: see section 2.

### EF Core 11 + Npgsql [V] https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/whatsnew, https://www.npgsql.org/efcore/release-notes/11.0.html
- `Npgsql.EntityFrameworkCore.PostgreSQL` **11.0.0 stable** (2026-11-20). [V NuGet]
- Complex types: now work with TPT/TPC; keys/indexes on complex-type properties; lambda chaining config; many bug fixes ("alternative to owned entities"). Good for value objects (Quantity, Nutrition) and JSON-column structured steps.
- Npgsql 11: JSON members of `ToJson()` complex types can be indexed (B-tree expression or explicit GIN); `EF.Functions.JsonContains/JsonExists` now work on complex types/owned JSON; `JsonPathExists` on PG17+; generated `tsvector` columns accept numeric inputs; temporal `WITHOUT OVERLAPS`/`PERIOD` on PG18; default target PG16; serialization failures (40001) and deadlocks (40P01) surface as `DbUpdateConcurrencyException`.
- Gaps: the EF Core 11 "what's new" **vector/hybrid search features are SQL Server only** (`VECTOR_SEARCH`, FREETEXTTABLE). The Npgsql 11 release notes mention **no pgvector changes**. Use the separate `Pgvector.EntityFrameworkCore` package [U: confirm it supports EF 11 and its version].
- Other: `FullJoin`, `MaxBy/MinBy` translation, better to-one join SQL, `dotnet ef database update --add`, `.config/dotnet-ef.json`, migration-ID in model snapshot (merge conflict on divergent branches). [V]

### Aspire
- Current: **Aspire 17.0.1 (2026-12-04)**, 17.0.0 on 2026-11-18; 13.6.x was the previous line (13.6.5 on 2026-11-10). [V] https://github.com/microsoft/aspire/releases
- Breaking in 17.0: minimum .NET is 10; `AddProject`/`AddCSharpApp`/`Aspire.AppHost.Sdk` deprecated in favour of path-based registration and standard SDK AppHosts; C# AppHosts need the Aspire CLI bundle. 17.0.1 moves Postgres EF integrations to Npgsql EF 11.0.0 on .NET 11. [V]
- `dotnet watch` has Aspire app-host integration in .NET 11 SDK. [V]
- **Recommendation**: use Aspire as the **local dev and integration-test orchestrator** (Postgres + pgAdmin, blob emulator, API, web, Playwright runs against the AppHost via `Aspire.Hosting.Testing` [U: confirm API shape in 17.x]). Do **not** couple production deployment to it; keep a plain `docker compose`/container deploy path. TUnit has first-class Aspire integration. [S]
- Risk: fast, breaking major cadence (13 -> 17 in a year). Pin versions, keep the AppHost thin.

**Recommendation:** .NET 11 everywhere (fixed constraint). STS is acceptable: plan the move to .NET 12 (the next LTS, expected Nov 2027 [U]).
**Runner-up:** stay on .NET 10 LTS only if a blocking dependency lacks net11 support (so far: MediatR-style libs target netstandard/net8 and work; Wolverine's NuGet page lists net9/net10 only [V], so verify before adopting).

---

## 2. Blazor in .NET 11 vs a TypeScript SPA

### State of Blazor in .NET 11 [V unless noted]
Sources: https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-11, https://learn.microsoft.com/en-us/aspnet/core/blazor/hosting-models, https://learn.microsoft.com/en-us/aspnet/core/blazor/progressive-web-app

- **Render modes**: static SSR, Interactive Server (circuit over SignalR), Interactive WebAssembly, Auto, set per component/page. Server mode has **no offline**; only WASM (standalone PWA) and Hybrid run offline. Wasm downloads the .NET runtime + assemblies (cached), is slower to first load, and Wasm is not near-native speed without AOT (AOT = bigger download). [V]
- .NET 11 additions that matter:
  - Static SSR gets **client-side form validation by default**, async validation, `TempData`, session state, `CacheView`, `EnvironmentView`. [V]
  - `QuickGrid` URL-driven paging/sorting; `Virtualize` supports variable item heights. [V]
  - Circuit pause/resume (auto-pause on hidden tab), server-triggered pause for deploys. [V]
  - WASM: `IHostedService` in the browser, env vars in `IConfiguration`, **Gateway dev server** replaces `WebAssembly.DevServer`, Aspire service-defaults template, Web Worker template (`blazorwebworker`) for off-main-thread work (useful for sync/image tasks). [V]
  - `UseAntiforgery()` no longer required in Blazor Web Apps. Relative `NavigateTo`/`NavLink`. [V]
  - `dotnet watch` restores automatic browser refresh for static SSR pages using Wasm/Auto. [V] Hot-reload **quality** for Razor edits is not independently benchmarked here. [U]
  - Experimental Blazor AI chat components (`Microsoft.AspNetCore.Components.AI`). [V]
- **Startup size/perf**: no hard .NET 11 numbers found. A C# Corner article claims .NET 11 shrinks Wasm apps (trimming of OTEL/hot-reload paths is confirmed in the release notes). [S] Measure transferred size and cold start on throttled mobile yourself in the spike.
- **PWA/offline**: the template service worker (`service-worker.published.js`) is **cache-first** for assets; it is plain web-standard service-worker JS, not Blazor-specific. Offline **data** (recipes, shopping list, pending edits) is your job: IndexedDB via JS interop (or SQLite-in-Wasm [U]), plus a sync/outbox design. [V/S]
- **Enhanced navigation**: works in static SSR + interactive islands; known friction is JS widgets that must re-init after enhanced nav. [U]
- **JS interop**: camera via `<input type=file accept=image/* capture>` (no JS needed) or `getUserMedia` (JS). Web Share Target is handled in the **service worker** (JS), which then hands data to the app. So the two features most important for this app (offline, share) live in JS regardless of framework.

### iOS and share-sheet import
- Web Share **Target** (receive shares into a PWA) is **not supported on iOS Safari**; WebKit bug 194593 open since 2019, still open in the latest material found (late 2025). [S] https://bugs.webkit.org/show_bug.cgi?id=194593. I found no 2026 evidence of change; re-check iOS 26.x/27 notes before finalising. [U for 2026]
- Web Share (outbound) is supported on iOS Safari 26.x. [S] https://caniuse.com/web-share
- Android Chrome supports `share_target` for installed PWAs. [S] https://developer.mozilla.org/en-US/docs/Web/Manifest/Reference/share_target
- **Practical iOS routes** (in order of effort): (1) paste-a-URL import box; (2) an iOS Shortcut that POSTs the shared URL to an import API with a personal token (no app needed); (3) email-in address; (4) a native iOS app with a Share Extension (Swift). A MAUI Blazor Hybrid app does not remove the need for native share-extension code. [U]

### Honest pros / cons for this app

| Concern | Blazor (Wasm-interactive PWA) | TS SPA (SvelteKit / React+Vite) |
|---|---|---|
| Single language, shared domain contracts/validation, one test stack (TUnit + bUnit + Playwright) | Strong | DTOs via OpenAPI codegen; two toolchains |
| Rich structured recipe editor with drag-drop ingredient groups | Weak ecosystem: SortableJS/Sortable wrappers via interop, MudBlazor DropZone (rejected kit) | Strong: dnd-kit, TanStack Form/Table, mature a11y primitives |
| Offline cooking mode and shopping list | Works (Wasm cached), but a large runtime download, JS service worker + IndexedDB hand-built | Mature tooling: Workbox, vite-plugin-pwa, TanStack Query persistence, Dexie, background sync |
| Image-heavy UI, lazy loading, responsive images | Fine (it is HTML/CSS) | Fine, plus better image/component ecosystem |
| First-load on mobile | Static SSR gives fast first paint; Wasm islands pay runtime cost | Smaller baseline bundle |
| "Truly professional look" | Achievable with Tailwind; fewer ready-made high-quality components | shadcn/ui (the original), Radix, Ark UI, etc. |
| Hot reload | OK in .NET 11 [U for quality] | Vite HMR: best in class |
| Hiring/community, LLM-assist quality for UI code | Smaller | Larger |
| Native-ish future | Blazor Hybrid (MAUI) can reuse components [V] | React Native/Capacitor separate path |

### Recommendation
**Blazor Web App**: static SSR for read-heavy pages (browse, search results, recipe view), **Interactive WebAssembly** for the editor, cooking mode and shopping list. Treat these as a **hand-written JS layer** (small TS modules: service worker, IndexedDB outbox, camera, share target, drag-drop) instead of fighting Blazor for them. Add an **explicit spike gate**: build (a) the ingredient-group drag-drop editor, (b) an offline cooking page that survives airplane mode on iOS Safari, (c) measure cold-start transfer size on a mid Android phone. If any fails, switch the front end to SvelteKit or React + Vite; the hexagonal backend and OpenAPI contract are unchanged by that choice.

**Runner-up:** SvelteKit (or React + Vite + TanStack) PWA against the same ASP.NET API, with shadcn-style components.

**Native app:** not required for v1. Needed only if iOS share-sheet import becomes a core flow; start with an iOS Shortcut/paste URL/email-in.

---

## 3. Blazor UI options (non-heavy)

Package facts [V from NuGet on 2026-12-06 unless noted]:

| Library | Version / date | Downloads | License | Targets | Notes |
|---|---|---|---|---|---|
| BlazorBlueprint.Components | 4.2.0, updated 2026-11-07 | 231.8K total | Apache-2.0 | net10.0 (deps need Microsoft.AspNetCore.Components.Web >= 10.0.14) | shadcn/ui design, "no Tailwind setup needed"; also publishes `BlazorBlueprint.Primitives` (headless) and Lucide icons package. Young, small-team. |
| LumexUI | 2.4.0, 2026-06-21 | 27.9K total | MIT | net8, net9 | Tailwind-based; low downloads and no release in ~5 months: maintenance risk |
| FluentUI Blazor (Microsoft) | 5.1.0, 2026-11-16 | ~5.0M total | MIT | net8-net11 | Official; Office/Fluent look; v5 is a new major (changes vs v4 [U]) |
| MudBlazor | 9.14.0, 2026-11-16 | 44.8M total | MIT | net8-net11 | Most popular; Material look (owner dislikes) |
| Radzen.Blazor | 13.4.2, 2026-12-02 | 24.1M total | MIT | net9-net11 | Data-heavy enterprise look |
| Blazorise | 2.4.4, 2026-11-30 | 7.5M total | Dual: source-available, paid tiers (Indie < EUR25k revenue, Professional, Enterprise) | net8-net11 | Framework-agnostic over Bootstrap/Tailwind providers; commercial licence |
| NeoUI, Lumeo, ShadCn.Blazor, BlazorCN | various | small | various | n/a | Other shadcn-ports seen on NuGet; single-maintainer, unverified [S/U] |

Sources: https://www.nuget.org/packages/BlazorBlueprint.Components, /LumexUI, /Microsoft.FluentUI.AspNetCore.Components, /MudBlazor, /Radzen.Blazor, /Blazorise.

### Recommendation
**Tailwind CSS v4 + your own design system, with `BlazorBlueprint.Primitives` for the hard, accessibility-sensitive widgets** (dialog, popover, combobox/select, tooltip, tabs, dropdown, toast) and plain Razor components for everything app-specific (RecipeCard, IngredientRow, StepList, CookingMode). Reasons: you own the look; you take only a thin headless dependency; swapping it out later is cheap; no Material/Fluent fingerprint.
- Tailwind v4 integrates with Blazor via the Tailwind standalone CLI or `@tailwindcss/cli` in an MSBuild pre-build target (scanning `.razor` files). Config is CSS-first in v4. [U: confirm current v4.x and the scan config for `.razor`]
- Mitigation for BlazorBlueprint's youth: depend on Primitives only, wrap each in your own component, keep wrappers thin, pin versions, and keep a fallback plan (copy the few primitives you need).
- Image-heavy and desktop-width layouts (sidebar + split pane, cooking-mode two-column) are Tailwind layout work, not component-library work.

**Runner-up:** FluentUI Blazor v5 (Microsoft-maintained, MIT, .NET 11 compatible). Best maintenance guarantee, but the look reads "Microsoft Office/Teams".
**Avoid** for this owner: MudBlazor (Material), Radzen (admin look), Blazorise (commercial terms, Bootstrap lineage).

---

## 4. Mediator and architecture

### MediatR licence
- MediatR went commercial: **13.0+** is under a dual licence (Reciprocal Public License 1.5 or a commercial licence from Lucky Penny Software); **12.5.0 is the last Apache-2.0 release**. Free Community tier exists for small organisations; pricing figures seen are from a reseller list. [S] https://github.com/LuckyPennySoftware/MediatR/discussions/1105, https://milanjovanovic.tech/blog/mediatr-and-masstransit-going-commercial-what-this-means-for-you. Treat the exact tier thresholds as [U].

### Candidates
| Option | Facts | Fit |
|---|---|---|
| **martinothamar/Mediator** | MIT [V github]; `Mediator.Abstractions` 3.0.2 (2026-03-22), 3.1.0-rc.1 pending, 16.1M downloads [V NuGet]; targets netstandard2.0 + net8.0; source generated, `ValueTask`, singleton lifetime default, pipeline behaviours (`IPipelineBehavior`, pre/post processors, exception handlers), Native-AOT friendly; limitations: no generic requests/notifications, MS DI only; put generator in the **outermost (host) project only** [V] | Best drop-in, almost MediatR-shaped API |
| Wolverine | MIT; 6.67.1 stable, 7.0.0-rc.7 (2026-12-06); net9/net10 listed [V NuGet]; durable inbox/outbox on Postgres, handler conventions, bigger programming model | Powerful but it is a framework, not a mediator; adopt only if you want durable messaging/outbox too |
| FastEndpoints | Endpoint framework with its own command bus [S, not re-verified] | Couples transport and handlers: conflicts with "mediator between transport and use-case" |
| Immediate.Handlers | Source-generated handlers [U: not re-verified] | Viable; smaller community |
| Hand-rolled | `ICommandHandler<TCmd,TResult>` + DI dispatcher + decorators for validation/transaction/logging | ~100 lines, zero licence risk, trivial to test |
| Brighter / Mediarq | Alternatives seen in comparisons [S] | Not needed |

### Recommendation
**martinothamar/Mediator** (MIT, source-generated) as the in-process mediator, with pipeline behaviours for validation, unit-of-work/transaction, authorization, and logging. Keep handler interfaces in the Application layer; register in the host. Wrap `ISender`/`IMediator` usage in transport adapters only (HTTP endpoints, MCP tools, background jobs) so the dependency is replaceable.
**Runner-up:** hand-rolled mediator (choose if the generator's "outermost project" rule or net11 compatibility [U: not explicitly confirmed on the page] bites).

### Hexagonal/clean vs vertical slice (opinionated)
- **Clean/hexagonal by layers** (Domain, Application, Infrastructure, Web): clear dependency direction and swappable adapters, but features scatter across 4 projects, and ceremony is high for CRUD-ish features.
- **Vertical slices** (feature folders: command/query + handler + validator + endpoint + tests): high cohesion, low ceremony, but easy to leak infrastructure into handlers and to duplicate rules if the domain model is anaemic.
- **Combine**: slices are the *unit of organisation* (`Recipes/CreateRecipe/`, `Shopping/AddItem/`), each slice has its handler depending only on **ports** (interfaces) and the **domain model**; adapters (EF Core repos/DbContext, blob store, AI, mail, clock) live in Infrastructure and implement ports. Pure domain types (Recipe aggregate, Quantity, Unit conversion) live in a shared Domain project with **no** framework deps. Transports (HTTP, MCP, Blazor server calls, jobs) only build a command/query and call the mediator. Enforce with architecture tests (NetArchTest or ArchUnitNET [U]) in TUnit: Domain references nothing; Application references Domain; slices do not reference each other's internals.
- For simple reads, let query handlers use EF projections directly (documented exception) instead of repository ports; use ports where behaviour must be swapped or faked in tests (blob, AI, clock, email).

---

## 5. Testing: TUnit, ASP.NET, Testcontainers, Playwright, BDD, bUnit

- **TUnit**: GitHub releases show **1.90.6 (2026-12-05)**; recent work on adaptive parallelism. [V] https://github.com/thomhurst/TUnit/releases. Built on Microsoft.Testing.Platform, source-generated, parallel by default. Mature enough (v1 shipped; 1.x with frequent releases). Discrepancy: a search snippet showed `TUnit.Playwright` 1.61.0 as latest on NuGet, which does not match the 1.90.x main package, so the snippet is likely a stale cache. [U]. Pin all TUnit.* packages to the same version.
- **ASP.NET Core integration**: package `TUnit.AspNetCore`; derive `TestWebApplicationFactory<Program>`; test base `WebApplicationTest<TFactory, TEntryPoint>`; hooks `ConfigureTestServices`, `ConfigureStartupConfiguration`, `SetupAsync`; `PerTestWebApplicationTest` for per-test fakes; `GetIsolatedName()` for parallel isolation. [V] https://tunit.dev/docs/examples/aspnet
- **Testcontainers Postgres**: documented pattern is a shared `IAsyncInitializer` wrapping `new PostgreSqlBuilder("postgres:18").Build()` injected via `[ClassDataSource<...>(Shared = SharedType.PerTestSession)]`. [V] (same page). Add Respawn or per-test schema/DB (`GetIsolatedName`) to isolate data. [U: Respawn not verified for PG18/net11]
- **Playwright**: `TUnit.Playwright` provides `PageTest`/`BrowserTest`/`ContextTest`, `[RecordVideo]`, `[CaptureOnFailure]`, `IParallelLimit` + `[ParallelLimiter<T>]` to cap concurrent browsers; install browsers with `playwright.ps1`. [V] https://tunit.dev/docs/examples/playwright. To E2E against the Blazor app you need a real Kestrel host (not `TestServer`) [U: general knowledge]; start the app via Aspire testing or a custom `WebApplicationFactory` that binds a port.
- **BDD**:
  - **Reqnroll.TUnit 3.3.4**; requires TUnit >= 1.3.25; .NET 8+. [V/S] https://docs.reqnroll.net/stable/integrations/tunit.html, https://www.nuget.org/packages/reqnroll.tunit/. Gherkin feature files + step bindings; scenario-level parallelism supported.
  - LightBDD with TUnit: not verified. [U]
  - Plain Given/When/Then method names + helper builders: zero dependencies.
- **bUnit**: README states it builds on xUnit, NUnit, MSTest **and TUnit**; the Microsoft Blazor test article lists only MSTest/NUnit/xUnit; the project template is xUnit-only; latest bUnit 2.15.2. [S] https://github.com/bunit-dev/bunit, https://learn.microsoft.com/aspnet/core/blazor/test. Depth of TUnit integration unverified, so prototype one component test first. [U]
- `dotnet test` in .NET 11 SDK: MTP-friendly options (`--maximum-failed-tests`, `--timeout`, per-assembly counts). [V]

**Recommendation:** TUnit for everything; Reqnroll.TUnit for a **thin layer of business-readable acceptance specs** (cook mode, import, scaling, shopping merge), executed at the use-case/API level with Testcontainers; plain TUnit + Given/When/Then naming for unit and slice tests; Playwright E2E kept to a small smoke set. Keep Gherkin to features the owner will actually read.
**Runner-up:** no Gherkin; Given/When/Then method naming only (cheaper, less drift).

---

## 6. PostgreSQL features, hosting, jobs, blobs, images

### Extension availability (checked 2026-12-06)

| Extension | Neon | Azure Flexible Server | AWS RDS | Supabase |
|---|---|---|---|---|
| pgvector (`vector`) | Yes, 0.8.7, PG14-19 [V] | Yes, 0.8.7 [V] | Yes, 0.8.x on PG18/19 [V] | [U: believed yes, listing page did not enumerate] |
| pg_trgm | Yes 1.6 [V] | Yes 1.6 [V] | Yes 1.6 [V] | [U] |
| unaccent | Yes 1.1 [V] | Yes [V] | Yes [V] | [U] |
| ltree | Yes [V] | Yes [V] | Yes [V] | [U] |
| citext | Yes [V] | Yes [V] | Yes [V] | [U] |
| pg_search (ParadeDB, BM25) | **No** ("Unavailable on all versions"; page points to Lakebase Search) [V] | Not in list [V] | Not in list [V] | [U] |
| pgvectorscale / VectorChord | Not listed [V] | Not listed (Azure offers its own **pg_diskann** 0.6.6 instead) [V] | Not listed [V] | [U] |
| pg_textsearch (Tiger Data BM25) | Not listed [V] | Not listed [V] | Not listed [V] | [U] |

Sources: https://neon.com/docs/extensions/pg-extensions, https://learn.microsoft.com/en-us/azure/postgresql/extensions/concepts-extensions-versions, https://docs.aws.amazon.com/AmazonRDS/latest/PostgreSQLReleaseNotes/postgresql-extensions.html, https://supabase.com/docs/guides/database/extensions (page does not enumerate).

Notes:
- Older Neon material (blog) said pg_search was available on Neon; the current extension page says unavailable. Trust the current page. [V vs S]
- pg_search (ParadeDB) is AGPL per Tiger Data's announcement (a competitor, so treat as [S]). **pg_textsearch v1.0** GA 2026-04-03, PostgreSQL licence, BM25 ranked search. [V] https://www.postgresql.org/about/news/pg_textsearch-v10-3264. Managed availability not confirmed. Postgres 19 appears in Azure/RDS lists (beta/preview); PG 18 is the safe target.

### Search design
- **Baseline (works on every managed host):** stored generated `tsvector` column per recipe (title weighted A, ingredients B, steps C, tags D) with `unaccent` + language config, GIN index; `pg_trgm` GIN index on title and ingredient names for typo tolerance and "did you mean"; `websearch_to_tsquery` for user queries. Npgsql 11 supports generated tsvector columns/expression indexes. [V]
- **Semantic:** `pgvector` embeddings (via an `IEmbedder` port), HNSW index (`vector` 0.8.x). Normalise dimension (e.g. 1024/1536) and keep embeddings in a separate table so recipe reads never pull the vector (EF 11 only omits vectors by default on SQL Server). [U for Npgsql behaviour]
- **Hybrid:** RRF in a single SQL query (CTE of top-N FTS ids + top-N vector ids, `1/(k+rank)` sum). EF Core cannot express this nicely for Postgres; use `FromSql` or a Dapper-style read port. The EF 11 docs' hybrid example is SQL Server only. [V]
- **BM25 extension**: skip at first; recipe corpus per household is small, so native `ts_rank_cd` is adequate. Revisit `pg_textsearch` if self-hosting. 
- `ltree`: only if you build a deep category/tag taxonomy; otherwise tag tables are simpler. `citext`: fine for emails/usernames; alternatively use a nondeterministic ICU collation [U].

### Row-level security for households
- RLS is workable with Npgsql: set `app.household_id` per connection/transaction (`SET LOCAL` inside the transaction, or a connection interceptor that sets it on open **and resets on return to the pool**), policies `USING (household_id = current_setting('app.household_id')::uuid)`; the application DB role must **not** be the table owner/superuser and not `BYPASSRLS`. [U: design guidance from general PG knowledge]
- Defence in depth only: also keep an EF global query filter on `HouseholdId`. RLS adds risk with pooled connections and migrations (use a separate migrator role). Decide whether it is worth it for v1; a global query filter plus tests may suffice.

### Background jobs
| Option | Facts | Verdict |
|---|---|---|
| **BackgroundService + `SELECT ... FOR UPDATE SKIP LOCKED` jobs table** | Hand-rolled; one table (`job`, status, run_at, attempts, payload); transactional enqueue with the business write (outbox) | **Recommended**: enough for image processing, URL import, AI parsing, embeddings |
| Hangfire + Hangfire.PostgreSql | `Hangfire.PostgreSql` 1.21.1 (2026-02-11) [V]; Hangfire core licence is LGPL-3 (Pro is commercial) [U] | Runner-up; gives dashboard and retries for free |
| TickerQ | 11.6.0 (2026-11-30); **current versions source-available** (TickerQ Software License v1.0); free Community tier only for orgs under US$5M revenue; older releases MIT/Apache [V] https://www.nuget.org/packages/TickerQ | Avoid: licence drift |
| Quartz.NET | Mature scheduler with ADO.NET Postgres store [U: not re-verified] | Only if you need cron-heavy scheduling |
| Wolverine durable | Postgres-backed inbox/outbox [S] | Only if adopting Wolverine wholesale |

### Blob storage and images
- Define an `IBlobStore` port. Adapters: local filesystem (dev/self-host), **S3-compatible** via AWSSDK.S3 (works with R2, Backblaze B2, MinIO-compatible servers) [U: provider specifics], Azure Blob. **Recommend S3-compatible as the primary adapter**, served via signed URLs or a CDN, with originals kept and derivatives (thumb/medium/large, WebP/AVIF) generated in a job. Check the licence/status of any self-hosted S3 server (MinIO's community edition changed during 2025) [U].
- **Image processing licences**:
  - **SixLabors.ImageSharp**: Six Labors Split License; build/runtime now **requires a licence key/file** in commercial use; the Apache-2.0 line is 2.x only (community forks FreeDotnetImageSharp/PinataLabs exist but are unaffiliated). [S] https://docs.sixlabors.com/articles/imagesharp/, https://www.github.com/SixLabors/ImageSharp/discussions/2151. Check current terms for a non-commercial/personal project [U].
  - **NetVips** (libvips bindings; MIT [U]): fast, low memory, good for resizing large camera photos; ships native binaries; HEIC/AVIF support depends on libvips build [U].
  - **Magick.NET** (ImageMagick; Apache-2.0 [U]), **SkiaSharp** (MIT [U]).
  - **Recommendation:** NetVips behind an `IImageProcessor` port; runner-up SkiaSharp. Verify licences and HEIC handling before committing. Alternatively, resize on the client before upload (canvas) to cut bandwidth, with server-side as the source of truth.

---

## 7. AI in .NET and the MCP C# SDK

### AI libraries
- **Official Anthropic C# SDK**: NuGet package `Anthropic` (version 10+ is the official SDK; <=3.x was the community tryAGI package, now `tryAGI.Anthropic`). NuGet listings showed 12.26.0 and 12.39.0 (stale caches), and the docs say **13.0.0 is the first release using API version 2026-10-21**, so current is >= 13. [V docs] https://platform.claude.com/docs/en/api/sdks/csharp. Requires .NET Standard 2.0+. Implements **`IChatClient`** from Microsoft.Extensions.AI.Abstractions (`client.AsIChatClient(model)`, `.UseFunctionInvocation()`), streaming, retries (2 by default), OpenTelemetry source `com.anthropic.sdk.csharp*`. [V] Non-English doc pages said "beta"; the English page no longer does. [S] Add `Anthropic.Bedrock/Vertex/Foundry` packages only if needed.
- **Microsoft.Extensions.AI**: 10.8.x current per the support policy page (10.8.2 on 2026-07-23); `Microsoft.Extensions.AI.Abstractions` 10.9.0 seen (2026-08-11). [S] https://dotnet.microsoft.com/en-us/platform/support/policy/extensions. Only the latest release is supported; pin and update regularly.
- **OpenAI .NET SDK**: not verified in this pass. [U] (`OpenAI` NuGet 2.x line, `Microsoft.Extensions.AI.OpenAI` adapter exists per the support policy listing [S]).
- **Structured outputs / vision**: use `IChatClient.GetResponseAsync<T>` with a JSON schema or the vendor structured-output feature, and image content parts for recipe photo OCR/parse. Confirm exact API for the Anthropic adapter before design. [U] Keep a **`IRecipeExtractor` port** returning a validated domain type, with schema-validation + a retry-on-parse-failure policy. Store model id and prompt version with each import for reproducibility.

### MCP C# SDK
- `ModelContextProtocol` / `ModelContextProtocol.AspNetCore` **1.0 released 2026-03-05** (full support for the 2025-11-25 spec) [S]; **2.0.0 on 2026-07-28** aligned to the **MCP 2026-07-28 spec**; **2.4.1 on 2026-12-04**. [V] https://github.com/modelcontextprotocol/csharp-sdk/releases
- ASP.NET Core server: streamable HTTP; **stateless is now the default** (`HttpServerTransportOptions.Stateless = true`); 2.2.0 added `HttpServerSessionMode` for hybrid stateful/stateless so clients on both spec revisions share one endpoint; 2.3.1 security patch hardening authenticated stateful sessions. [V]
- Authorization model: the SDK is a **resource server** helper: Protected Resource Metadata (RFC 9728) plus standard ASP.NET JWT-bearer/authorization (`RequireAuthorization`), not an authorization server; put authz checks in middleware. [S] https://devblogs.microsoft.com/dotnet/release-v10-of-the-official-mcp-csharp-sdk/ (title says v10; refers to the 1.0 line), https://den.dev/blog/mcp-csharp-sdk-authorization/. Client side: PKCE S256 and issuer validation enforced (1.4.2/2.4.0). [V]
- The SDK page did not mention .NET 11; assume works (netstandard/net8+) but test. [U]
- MCP tools should be a **transport adapter** that calls the same mediator commands/queries as HTTP; no business logic in the tool classes.

---

## 8. Auth: Identity + passkeys + OAuth 2.1 AS for remote MCP

### MCP authorization requirements (spec 2026-07-28)
- Servers SHOULD support **OAuth Client ID Metadata Documents (CIMD)**: `client_id` is an HTTPS URL; the AS fetches/validates the document; advertised via `client_id_metadata_document_supported: true` in AS metadata. **Dynamic Client Registration is deprecated** in the 2026-07-28 revision (kept for back-compat); the 2025-11-25 revision had CIMD as SHOULD and DCR as MAY. [S] https://modelcontextprotocol.io/specification/2026-07-28/basic/authorization/client-registration (search snippet; verify wording on the page). The IETF draft is at -03 (Nov 2026). [S] https://datatracker.ietf.org/doc/html/draft-ietf-oauth-client-id-metadata-document
- **Claude connectors**: Claude picks CIMD only if the AS advertises `client_id_metadata_document_supported: true` **and** `"none"` in `token_endpoint_auth_methods_supported`; otherwise falls back to DCR. claude.ai/Desktop/mobile share a confidential client with callback `https://claude.ai/api/mcp/auth_callback` (register client id/secret on your AS); Claude Code uses its own CIMD and loopback redirects. [S] https://www.claude.com/docs/connectors/building/authentication. Re-read this page when building; ChatGPT's requirements not verified. [U]
- Also needed: PKCE S256, RFC 8707 resource indicators (audience binding) [S], RFC 9728 PRM on the MCP server, RFC 8414 AS metadata.

### Options
| Option | Facts | Fit |
|---|---|---|
| **ASP.NET Core Identity** | Passkeys (WebAuthn) built in (.NET 10), .NET 11 adds AAGUID names, TimeProvider [V]; Google via `AddGoogle` | User store + web login UI. Not an OAuth AS. |
| **OpenIddict** | `OpenIddict` 7.10.1 (2026-12-03), 8.0.0-preview in flight, Apache-2.0, lists net11.0 dependencies, 32.5M downloads [V NuGet]; embeds in the same ASP.NET app and EF Core/Postgres store; supports authorization code + PKCE, refresh tokens, introspection, validation | Best embedded fit. **No evidence found of built-in CIMD or RFC 7591 DCR** (only an open question about dynamic client registration in its tracker). [U] Plan to implement CIMD yourself (see below). |
| **Keycloak** | 26.7.0 (2026-07-09): **experimental** CIMD support (feature `cimd`, client profile executor + policy); 26.8 planned to move toward Preview; **RFC 8707 resource indicators not supported** (main gap vs 2026-07-28 spec) [S] https://www.keycloak.org/securing-apps/mcp-authz-server, https://www.keycloak.org/2026/07/keycloak-2670-released.html | Heavy to operate for a household app; experimental CIMD. |
| Duende IdentityServer, Authentik, ZITADEL, Ory Hydra | Not evaluated in this pass | [U] Duende is commercial above revenue thresholds. |

### Recommendation
**ASP.NET Core Identity** (passkeys primary, Google as external login) as the user directory and login UI, plus **OpenIddict** as an in-process **authorization server** for MCP clients and first-party app tokens, using the same Postgres. Implement a small, isolated **CIMD adapter**: when `client_id` is an HTTPS URL, fetch with SSRF protections (no private IPs, size/time limits, cache with TTL, require `client_id` match, redirect_uris from the document, public client, PKCE S256 only), and create a transient `OpenIddictApplication` view; also expose `client_id_metadata_document_supported` in the AS metadata; keep a minimal DCR endpoint behind a flag for older clients; pre-register the Claude shared client (redirect `https://claude.ai/api/mcp/auth_callback`) and ChatGPT's. The MCP server (ModelContextProtocol.AspNetCore) acts as a **resource server** validating OpenIddict tokens locally (`OpenIddict.Validation.AspNetCore`) with audience = MCP resource URL.
- Why not delegate to Keycloak: experimental CIMD and missing RFC 8707 in 26.7, plus an extra stateful service to run and patch.
- Why this is the top risk: custom CIMD/DCR is security-sensitive code, and the spec and IETF draft are still moving.

**Runner-up:** Keycloak (26.8+) as a separate IdP once CIMD and resource indicators are stable, with the app and MCP server as pure resource servers.

---

## Biggest risks (ranked)

1. **Custom CIMD/DCR on OpenIddict** (security-critical, spec still evolving, no verified built-in support). Needs threat-model review and interop tests with real Claude and ChatGPT connectors.
2. **Blazor offline/PWA and drag-drop editor**: the app's differentiating features live in JS and service-worker territory; iOS Safari storage eviction and no Web Share Target. Mitigate with the spike gate and a SvelteKit/React fallback behind the same API.
3. **Young ecosystem dependencies**: BlazorBlueprint (231K downloads, single vendor), Reqnroll.TUnit, bUnit+TUnit integration, TUnit's fast release cadence (1.90.x), Aspire's rapid majors (13 -> 17 in a year, breaking changes).
4. **Search stack limits on managed Postgres**: no pg_search/pgvectorscale/VectorChord on Neon/RDS/Azure; stay on FTS + trgm + pgvector; EF Core has no Postgres hybrid-search helpers (raw SQL needed).
5. **Licence drift**: MediatR (RPL/commercial since 13), TickerQ (source-available), ImageSharp (licence key enforcement), Blazorise (commercial). Prefer MIT/Apache-2.0 components and wrap them behind ports.
6. **STS support window**: .NET 11 support ends about Nov 2028 [S]; schedule the .NET 12 LTS upgrade.
