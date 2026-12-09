# Architecture

Status: draft for review, 2026-12-06. Versions are from [research/04-tech-stack.md](../research/04-tech-stack.md); items that research could not verify are listed under Open questions.

## Stack

| Concern | Choice | Runner-up | Why |
|---|---|---|---|
| Runtime | .NET 11 (GA 2026-11-10, STS), C# 15 | n/a | Ground rule. C# 15 unions suit result and proposal types. |
| Async | Runtime async, on for every project (`runtime-async=on` in `Directory.Build.props`) | Compiler state machines: set `<UseRuntimeAsync>false</UseRuntimeAsync>` in a project | Cleaner live stack traces and lower overhead. The .NET 11 libraries are built this way. |
| Database | PostgreSQL 18 | n/a | Ground rule. |
| ORM | EF Core 11 + Npgsql 11, raw SQL for search | Dapper for read models | EF 11 vector and hybrid search helpers are SQL Server only, so search queries are hand-written SQL. |
| Search | `tsvector` + `pg_trgm` + `unaccent` + `pgvector` (HNSW), fused with reciprocal rank fusion | ParadeDB `pg_search` | The chosen extensions exist on Neon, Azure and RDS. `pg_search` does not, and would tie us to self-managed Postgres. Built so far: `tsvector`, `pg_trgm` and `unaccent`, ranked lexicographically ([ADR 0037](../decisions/0037-recipe-search.md)); `pgvector` and fusion come with semantic search. |
| Mediator and background jobs | Wolverine (MIT): in-process command and query bus, plus durable Postgres inbox and outbox for jobs | martinothamar/Mediator + a jobs table with `FOR UPDATE SKIP LOCKED` | One tool for dispatch, reliable background work, retries and scheduling. See [ADR 0001](../decisions/0001-wolverine-for-messaging.md). |
| Blob storage | `IBlobStore` in `Repositories` with an S3-compatible data source (`KungFood.DataSources.S3`, floci emulator in dev) | Azure Blob adapter | Portable. MinIO was the first choice, but its community images are no longer published. See [ADR 0008](../decisions/0008-s3-emulator-and-blob-keys.md). |
| Images | Meziantou.Framework.Imaging (MIT, fully managed) behind an `IImageProcessor` port | NetVips | No native dependencies, decodes iPhone HEIC, encodes AVIF and WebP, targets .NET 11. Very new, so it sits behind a port. See [ADR 0002](../decisions/0002-managed-image-processing.md). |
| AI | `Microsoft.Extensions.AI` (`IChatClient`) behind `IModelGateway`; Bedrock (`AWS.Bedrock.MEAI`), the official `Anthropic` SDK and the `OpenAI` SDK (also OpenRouter and Ollama) as providers, chosen by configuration | A single vendor SDK | One abstraction, provider swap by configuration. See [ADR 0023](../decisions/0023-model-gateway.md). |
| MCP | `ModelContextProtocol.AspNetCore` 2.x, stateless streamable HTTP | n/a | Official SDK. It is a resource server only. |
| Auth | ASP.NET Core Identity (passkeys, Google sign-in) + embedded OpenIddict as the OAuth 2.1 authorization server for MCP clients | Keycloak | Keeps one deployable. |
| Local orchestration | Aspire AppHost | n/a | Ground rule. One command starts everything the app needs. |
| Tests | TUnit, Aspire.Hosting.Testing, TUnit.Playwright, Reqnroll.TUnit | n/a | Ground rule. |

## Local environment: Aspire runs everything

Ground rule: Aspire orchestrates the whole system locally and for tests.

1. `KungFood.AppHost` is the single definition of the system: the web host, Postgres with its extensions, the blob store (the floci S3 emulator), the Playwright fetch worker, and stand-ins for external services (a fake model provider, a fake Google Drive, a mail catcher).
2. `aspire run` is the only way to start the app locally. No README list of containers to start by hand, no docker compose file kept beside it.
3. Every resource the app talks to is declared in the AppHost and reached through Aspire service discovery and connection strings, never a hard-coded localhost port.
4. Integration and acceptance tests start the same AppHost through `Aspire.Hosting.Testing`, so tests run against the topology developers run. We do not maintain a second, test-only wiring with raw Testcontainers.
5. The AppHost has a test mode that swaps real external services for fakes and uses throwaway volumes, so a test run is hermetic and needs no API keys.
6. The Aspire dashboard is the place to read logs, traces and metrics. OpenTelemetry is wired from the first commit, including spans around model calls and import pipeline stages.
7. Coding agents use the same entry points: start with Aspire, read state from the dashboard and its MCP server rather than guessing at processes and ports.

Pure tests (the Kitchen engine, use-case specs with in-memory fakes) need no infrastructure and run without starting the AppHost, which keeps the red-green loop in seconds. They run from the same `dotnet test` invocation.

Production deployment is a separate decision. Aspire can generate deployment artefacts, but nothing in the design depends on that.

## Backend shape: ports and adapters, vertical slices inside

You asked for my view on hexagonal versus vertical slice. They answer different questions, and we should use both. See [ADR 0004](../decisions/0004-ports-and-adapters-layout.md) for the layout.

1. **Ports and adapters decide where dependencies point.** The core knows nothing about HTTP, Postgres, LLM vendors or Google. It talks to them through ports. This matters here more than usual because we have unusually many adapters on both sides: three ways in (HTTP API for the web app, MCP tools, background jobs) and many ways out (Postgres, blob store, model providers, page fetchers, Drive, CalDAV).
2. **Vertical slices decide how the core is organised.** Instead of `Services/`, `Repositories/`, `Dtos/` folders, each use case is a slice: its commands and queries in `Application/<Slice>/`, its handlers in `Interactors/<Slice>/<Slice>Handlers.cs`. A change to "import recipe from URL" touches one folder in each of those two projects.

The mediator sits exactly where you put it: between transport and use case. The web endpoint, the MCP tool and a background job all send the same `ImportRecipeFromUrl` command. That is the payoff. Handlers receive ports through ordinary dependency injection, as you described.

A request flows: controller → `IMessageBus` → `Handle` in `KungFood.Interactors` → a port in `KungFood.Repositories` → its adapter in `src/DataSources`.

Wolverine is the bus. Three constraints keep it from leaking:

1. Transports call only `IMessageBus`. Handlers reach the outside world only through ports.
2. `Domain`, `Kitchen`, `Application` and `Repositories` never reference Wolverine. Only `Interactors`, the data source that provides durability, and the host do.
3. Work that must survive a restart (imports, image variants, photo reads, embeddings, connector sync) is published through the durable outbox in the same transaction as the data change that caused it.

Rules, enforced by architecture tests:

1. `Domain` references `Kitchen` only. `Kitchen` references nothing.
2. `Application` holds commands, queries, their result types and refusals. It references `Domain` and `Kitchen`. It has no handlers and no ports.
3. `Repositories` holds the ports: interfaces only, one per file, over Domain types. It references `Domain` and `Kitchen` and no package.
4. `Interactors` holds the Wolverine handlers, services shared between handlers, and the Wolverine setup. It references `Application`, `Domain`, `Kitchen` and `Repositories`, and the `WolverineFx` package only. It never references EF Core or Npgsql, and never a data source.
5. A data source implements ports with `internal sealed` classes. It references `Domain`, `Kitchen` and `Repositories`, never `Application`, because an adapter that can name a use case is not an adapter. There is one library per data source type.
6. Only `Interactors` declares handlers. A slice has one `[WolverineHandler]` class named `<Slice>Handlers`, with one `Handle` overload per message.
7. Transports contain no logic: map request to command, send, map result to response.
8. A slice may not call another slice's handler. Shared behaviour moves into the domain, or into a service in `Interactors` that both handlers call.
9. Wolverine middleware handles cross-cutting concerns once: validation, transaction, logging, AI budget. Household scoping is not middleware; see [Household scoping](#household-scoping).

### Household scoping

Built in issue 44, decided in [ADR 0007](../decisions/0007-household-scoping.md). Every command and query carries the household it acts in, as a `Caller` (`AccountId`, `HouseholdId`) from `KungFood.Domain/Households`, and every repository method over household data takes `Guid householdId` and treats another household's data as absent. A transport never builds a `Caller` from a request: it takes the account id from the session (over HTTP the `HouseholdMember` authorization policy does this, and the action reads the `Caller` from `HttpContext`), sends `ResolveCaller(accountId, householdId)` for the household the client names, which succeeds only for a member and otherwise refuses with `NoSuchHousehold` (the same answer as for a household that does not exist), and puts the result in the household-scoped message, which implements `IHouseholdScoped`. A message or port method that must work outside a household (accounts, listing an account's households) is listed, with a reason, in the architecture test's allow-list (`tests/KungFood.Architecture.Tests/HouseholdScopeAllowList.cs`). `HouseholdScopeRules` in the architecture tests fail on a handled message that neither implements `IHouseholdScoped` nor is listed, on a port method that neither takes `householdId` nor is listed, on a listed entry with no reason or one that is stale (the message is scoped, or the method is gone or takes `householdId`), and on a `new Caller(` outside `KungFood.Interactors/Households`. Postgres row-level security is the second line, built in issue 45 and decided in [ADR 0013](../decisions/0013-row-level-security.md): the application connects as a role that cannot bypass it, forced policies on `Households`, `HouseholdMembers`, `Eaters` and the recipe tables read a transaction-local `kungfood.household_id` that the Postgres data source sets from each port's `householdId`, and an integration test fails when a household table has no forced policy.

### HTTP transport

The HTTP API is controllers, not minimal APIs ([ADR 0005](../decisions/0005-controllers-openapi-scalar.md)). The aim is that each action's signature and attributes say what it returns.

1. Controllers live in `src/KungFood.Web/Controllers/`: `public sealed class XController(IMessageBus bus) : ControllerBase` with `[ApiController]`, an absolute `[Route("/api/...")]` and a named route on each verb attribute, `[HttpGet(Name = "...")]`. The route name becomes the OpenAPI `operationId`, and so the name of the generated TypeScript function.
2. An action returns `ActionResult<T>` or `Task<ActionResult<T>>` and carries a `[ProducesResponseType<T>(StatusCodes.StatusXXX)]` for every status it can return. Its XML `<summary>` and `<response code>` docs flow into the OpenAPI document. Request and response types live in `KungFood.Contracts`, one per file.
3. Errors are RFC 9457 problem details (`AddProblemDetails`, `UseStatusCodePages`, and `ProducesErrorResponseType(typeof(ProblemDetails))` for the assembly). A 404 or 405 under `/api` has a `application/problem+json` body. Bodies are JSON only.
4. The OpenAPI document is served at `/openapi/v1.json` and Scalar at `/scalar`, in the Development environment only. The AppHost runs the `api` resource as Development and links Scalar from the dashboard. Scalar's agent, MCP, telemetry and developer-tools features are off because they call Scalar's own service. Both paths are left out of the SPA fallback, so in Production they are 404.
5. The document is committed as `src/web/openapi.json`; the web app's TypeScript client is generated from it (`npm run generate:api` in `src/web`; `npm run check:api` fails in CI when the generated files are stale, so an API change commits `openapi.json` and the regenerated client together). `KungFood.Web.Tests` fails when the served document differs from the committed one. To update it, run `UPDATE_GOLDEN=1 dotnet test --project tests/KungFood.Web.Tests`, which rewrites the file and fails once on purpose; read the diff, commit it, and run the tests again without the variable.
6. Architecture tests (`TransportRules`) forbid `MapGet`, `MapPost` and the like in `KungFood.Web`, require every controller to be a sealed `ControllerBase` with `[ApiController]`, require `[ProducesResponseType]` on every action, and forbid EF Core and Npgsql in the host.

### Solution layout

```
src/
  KungFood.Domain/            Recipe, Quantity, Food, Plan aggregates. Pure C#.
  KungFood.Kitchen/           Measurement engine: units, scaling, rounding. Pure C#. Authority for the TypeScript port.
  KungFood.Application/
    Recipes/                  ImportRecipeFromUrl, ScaleRecipe, ... commands, queries, results, refusals
    Planning/
    Pantry/
    ...
  KungFood.Repositories/      The ports: IRecipeStore, IBlobStore, IModelGateway, IPageFetcher, ... Interfaces only.
  KungFood.Interactors/
    Recipes/RecipeHandlers.cs One [WolverineHandler] class per slice
    Planning/PlanningHandlers.cs
    InteractorServices.cs     AddKungFoodInteractors: handler discovery and code generation
  DataSources/
    KungFood.DataSources.Postgres/   EF Core context, migrations, repositories, Wolverine's Postgres message store
    KungFood.DataSources.S3/         The blob store adapter over any S3-compatible service
    KungFood.DataSources.Models*/    The model gateway and one library per model SDK family (Bedrock, Anthropic, OpenAI)
    KungFood.DataSources.<Type>/     Later: Drive, CalDAV, one library each
  KungFood.Migrator/          Console app that applies pending EF Core migrations, creates Wolverine's tables, gives the application role its login and grants, and exits
  KungFood.Contracts/         Request and response DTOs; source of the OpenAPI document
  KungFood.Web/               Host and composition root: HTTP API, MCP endpoint, OAuth server, public share pages
  web/                        Vue app (Vite, Nuxt UI, PWA) with the TypeScript Kitchen port
  fixtures/kitchen/           Golden tables shared by the C# and TypeScript engines
  KungFood.AppHost/           Aspire: the whole system, for local runs and tests
  KungFood.ServiceDefaults/   Telemetry, health checks, service discovery
tests/
  KungFood.Kitchen.Tests/     Golden tables and property tests
  KungFood.Specs/             Behaviour specs through the bus with fake ports
  KungFood.Testing/           Fakes and port contracts shared by Specs and Integration.Tests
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
| Application | Domain, Kitchen |
| Repositories | Domain, Kitchen |
| Interactors | Application, Domain, Kitchen, Repositories |
| DataSources.Postgres, DataSources.S3 (and every other data source) | Domain, Kitchen, Repositories |
| ServiceDefaults | nothing |
| Migrator | DataSources.Postgres, ServiceDefaults |
| Web | Application, Interactors, Contracts, ServiceDefaults, DataSources.Postgres, DataSources.S3 |
| AppHost | nothing |

The architecture tests read the csproj files and fail on any other reference. They also fail if `Domain`, `Kitchen`, `Application` or `Repositories` resolve, directly or transitively, any Wolverine, EF Core, Npgsql, ASP.NET Core or Aspire package; if `Repositories` resolves any package at all or declares anything but interfaces; if `Interactors` resolves EF Core, Npgsql, ASP.NET Core or Aspire; if a data source references `Application` or `Interactors` references a data source; if a handler lives outside `Interactors`, lacks `[WolverineHandler]` or is not named `<Slice>Handlers`; if a `.cs` file declares more than one top-level type; and if a project under `src/` (or `src/DataSources/`) has no rule.

The blob store is `IBlobStore`: `StoreAsync`, `ReadAsync` and `RemoveAsync`, each taking `Guid householdId` and never a key. A read of another household's blob answers null and a remove answers false. `KungFood.DataSources.S3` issues the `BlobId`, composes the object key `households/{householdId}/blobs/{id}` inside the adapter, and registers itself with `AddKungFoodS3(this IHostApplicationBuilder)`, which also adds a `blob-store` check to `/health`. The AppHost runs the `floci/floci` emulator as `s3`, creates the private `blobs` bucket from `s3/create-buckets.sh`, and gives the API `AWS__ServiceURL`, the region, a dummy key pair and `BlobStore__Bucket`. Each port with an adapter has one contract in `KungFood.Testing`; the in-memory fake passes it in Specs and the real adapter passes it against the emulator in Integration.Tests.

The AppHost is a plain `Microsoft.NET.Sdk` project (`Aspire.AppHost.Sdk` is obsolete in Aspire 17) with the packages `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet` and `Aspire.Hosting.PostgreSQL`. It has no project references. It adds the API by path: `builder.AddDotnetProject("api", "../KungFood.Web/KungFood.Web.csproj")`, with an explicit `WithHttpEndpoint()` because a path-added project has no launch profile.

Postgres runs the `pgvector/pgvector:pg18` image. The first EF Core migration, in `KungFood.DataSources.Postgres`, installs `pg_trgm`, `unaccent`, `citext` and `vector` in the `kungfood` database. The AppHost runs `KungFood.Migrator` once the database is ready, and the API waits for it to finish successfully before it starts, so no schema is created by hand or at request time. Running it again on an up-to-date database applies nothing. The same step creates Wolverine's message storage tables in the `wolverine` schema.

Wolverine is wired in two halves so that `Interactors` never sees EF Core or Npgsql. `KungFood.Interactors` exposes `AddKungFoodInteractors(this IHostApplicationBuilder, Action<WolverineOptions>? configure = null)`, which registers Wolverine and discovers the Interactors assembly. `KungFood.DataSources.Postgres` exposes `AddKungFoodPostgres(this IHostApplicationBuilder)` for the `NpgsqlDataSource`, the `KungFoodDbContext` and the repositories, and `UseKungFoodPostgres(this WolverineOptions, IConfiguration, string schema = "wolverine")` for durability: the Postgres message store, EF Core transactions applied automatically, and durable local queues. The host composes them:

```csharp
builder.AddKungFoodPostgres();
builder.AddKungFoodInteractors(options => options.UseKungFoodPostgres(builder.Configuration));
```

The API never creates Wolverine's tables and fails to start if they are missing (`AutoCreate.None`). The Migrator registers Wolverine with `UseKungFoodPostgres` alone and calls `SetupMessageStoreAsync()`. The connection string reaches the API only through Aspire, and the Postgres health check is part of `/health`.

Add a migration with the EF Core tool from `dotnet-tools.json`, from the repository root. Migrations live in `Migrations/` inside the data source project:

```
dotnet ef migrations add <Name> --project src/DataSources/KungFood.DataSources.Postgres --startup-project src/KungFood.Migrator --output-dir Migrations
```

Test projects that exist so far: `KungFood.Architecture.Tests`, `KungFood.Integration.Tests`, `KungFood.Kitchen.Tests`, `KungFood.Web.Tests` and `KungFood.Specs`. Each other test project is created by the slice that adds its first test, because an empty test project fails `dotnet test`.

`KungFood.Specs` references `Application` and `Interactors` and hosts Wolverine in-process in mediator-only mode (no persistence, no transports) through `AddKungFoodInteractors`, discovering the real handlers. It must not reference a data source, EF Core, Npgsql or Aspire; the architecture tests enforce this. The first command in a process pays about one second of handler compilation, and later specs take 15 to 30 milliseconds.

A modular monolith, one deployable. Modules (Recipes, Import, Kitchen, Planning, Pantry, Shopping, Households, Integrations) are folders with enforced boundaries, not services.

## Auth

Built in issue 42: sign-in with a passkey and a cookie session for the single-page app. Households (44) are below. Google sign-in (43) is the second way in, below. The OAuth server for MCP clients comes later. The web app's sign-in screens are built (66) for passkeys; their Google button is a later change that uses the endpoints below. See Frontend below.

1. **Accounts and passkeys.** ASP.NET Core Identity's built-in passkey (WebAuthn) support runs the ceremony, in `KungFood.Web/Auth` only. An account has a unique email (stored lower case, not verified yet), a display name and passkeys. There are no passwords and no password endpoints. The tables are `Accounts` and `AccountPasskeys`, plain EF entities of the Postgres data source (`Account`, `Passkey`) that hold only the columns we use; the email column is `citext` with a unique index. Roles and tokens are left out until a slice needs them; external logins have their own table, `AccountExternalLogins` (item 9). See [ADR 0006](../decisions/0006-identity-stays-in-the-transport.md).
2. **Where the line sits.** Our rules (email is valid and unique, display name is required and at most 100 characters) are the messages in `KungFood.Application/Accounts` (`StartRegistration`, `RegisterAccount`, `GetAccount`, `FindAccountByPasskey`, `ListPasskeys`, `GetPasskey`, `RecordPasskeyUse`, `RemovePasskey`), handled by `AccountHandlers` in `KungFood.Interactors/Accounts` over the `IAccountRepository` port, with specs. They answer with a FluentResults `Result`, and each refusal (`EmailInvalid`, `DisplayNameMissing`, `DisplayNameTooLong`, `EmailTaken`, `NoSuchAccount`, `NoSuchPasskey`) is its own `Error` class. `Account` and `Passkey` are the Domain records; `Passkey` carries everything Identity's `UserPasskeyInfo` needs to round-trip, in native .NET types. The ceremony itself (creation and request options, attestation and assertion checks, the short-lived challenge cookie, signing in) is Identity's `SignInManager`, called from `AuthController`, because it is bound to the request and its cookies. Identity reads and writes through `AccountStore`, an `IUserStore<SessionAccount>` and `IUserPasskeyStore<SessionAccount>` in `KungFood.Web/Auth` whose every call is a message over the bus; `SessionAccount` is the transport's own Identity user type and is never stored. The flow is Identity, then `AccountStore`, then the bus, then `AccountHandlers`, then `IAccountRepository`, then the Postgres adapter, which maps rows to Domain records. No Identity type or package exists below `KungFood.Web`, and `KungFood.Web` names a data source only in `Program.cs`; architecture tests enforce both. `RegisterAccount` stores the account and its first passkey in one transaction, so a registration that fails leaves nothing behind.
3. **Endpoints**, all in `AuthController` under `/api/auth/`: `register/begin`, `register/finish`, `sign-in/begin`, `sign-in/finish`, `sign-out`, `GET me`, `GET providers` (which outside providers are set up, anonymous) and `GET sign-in-methods` (the passkey count and linked outside logins of the signed-in account). The Google routes are in `GoogleController` (item 9). Sign-in uses discoverable credentials, so the visitor types no email. Registration begins by sending an email and display name; the response is the WebAuthn creation options, and the finish call sends back the credential as the browser serialised it, as the JSON request body (`credential`, declared in the OpenAPI document). A failed finish creates no account and no passkey. A refusal is an RFC 9457 problem whose `type` is a stable `urn:kungfood:problem:<slug>`, listed in [doc/problems.md](../problems.md).
4. **Session.** Identity's application cookie `kf.session`: HttpOnly, Secure, `SameSite=Lax` (Google sign-in needs Lax), sliding 14 day expiry. The challenge cookie for the two-step ceremonies has the same flags. Unauthenticated requests get 401 and forbidden ones 403, never a redirect.
5. **Protected by default.** The authorization fallback policy requires a signed-in account for every endpoint under `/api` that does not carry `AllowAnonymous`. Only the four begin and finish actions, `GET providers`, the Google sign-in actions, the OpenAPI document and Scalar opt out. A request that matches no endpoint gets the router's 404 or 405, not a 401. A new endpoint is protected until it says otherwise.
6. **CSRF.** The session cookie is sent automatically, so every request under `/api` other than GET and HEAD must carry the header `X-KF-Request: 1`, or it is refused with 400 (`missing-request-header`). One middleware enforces it. A cross-site form or navigation cannot add a custom header, and a cross-origin fetch that adds one needs a CORS preflight the API never grants. The web app's API client (`src/web/src/api/index.ts`) sets the header on every call and throws an `ApiProblem` for a refusal. The Google routes are all GET, because a browser cannot add a header to a redirect; the OIDC state and correlation cookie are their forgery defence ([ADR 0015](../decisions/0015-google-sign-in.md)).
7. **Relying party.** `Passkeys:ServerDomain` (the relying party id) and `Passkeys:Origins` (the exact origins that may create or use passkeys) come from configuration, and the host will not start without them. The AppHost supplies `localhost` and the Vite dev server's origin, because the browser reaches the API through that server. Production sets its own values.
8. **Tests.** The integration tests drive the real endpoints through the Vite proxy with a software authenticator (an ES256 key, "none" attestation, signed assertions) kept in the test project. It does not model attestation formats, other algorithms, extensions or real sign counters.
9. **Google sign-in** (issue 43, [ADR 0015](../decisions/0015-google-sign-in.md)). ASP.NET Core's OpenID Connect handler, in `KungFood.Web/Auth`, runs the authorization code flow with PKCE against Google and validates state, nonce and the ID token. The flow is `GET /api/auth/google/sign-in` (or `link`, which needs a session), Google, the handler's callback `/api/auth/google/callback`, then `sign-in/complete` (or `link/complete`), which reads the short-lived `kf.external` cookie, sends a message over the bus and issues the same `kf.session` cookie as a passkey sign-in. `returnUrl` is followed only when it is a local path. The core learns only an external login, `(provider, subject)` belonging to an account: `SignInWithExternalLogin`, `LinkExternalLogin` and `ListExternalLogins` in `KungFood.Application/Accounts`, four methods on `IAccountRepository`, and the table `AccountExternalLogins` (primary key provider and subject, no row-level security because a sign-in finds it before any household is known). The rules:
   1. The link is keyed on Google's `sub`, never on the email. A subject belongs to one account; linking one that belongs to another is refused (`external-login-taken`).
   2. A first sign-in creates an account and its first household exactly as passkey registration does. An unverified Google email never creates or matches an account (`external-email-unverified`).
   3. A new visitor whose verified email is already an account's email is refused (`external-email-in-use`), never merged. They sign in the way they did before and link Google from their account.
   4. No unlinking yet.
   5. Configuration is `Google:ClientId`, `Google:ClientSecret` and optionally `Google:Authority`, supplied by the AppHost parameters `google-client-id` and `google-client-secret` (secret). With none set the app starts and the Google routes answer `external-sign-in-not-configured`. See "Setting up Google sign-in" in the [Web README](../../src/KungFood.Web/README.md).
   6. A browser that is refused is redirected to `/sign-in?problem=<slug>` (or `/account?problem=<slug>` when linking) instead of being shown JSON; a script still gets the problem (ADR 0015, decision 13).
   7. Tests: specs through the bus, integration tests through the real API, and two acceptance journeys in a real browser, all against the in-process stand-in provider (`StandInGoogle`, in `tests/KungFood.StandIns`).

### Households

Built in issue 44. Terms are in the [glossary](../GLOSSARY.md).

1. **Model.** `Household` (id, name, members) and `Member` (account id, display name, role) in `KungFood.Domain/Households`. A role is Owner or Member. An account may belong to several households; nothing creates a second one yet. The tables are `Households` (`Id`, `Name`) and `HouseholdMembers` (`HouseholdId`, `AccountId`, `Role` as text), keyed on the pair, with cascading foreign keys to both parents and an index on `AccountId`.
2. **A household is created when an account is registered.** The first sign-in of a new person is the end of registration, so `RegisterAccount` starts `Household.StartedBy(account)`, named "<display name>'s household" with the account as its owner, and `IAccountRepository.RegisterAsync` stores account, first passkey, household and membership in one transaction. A registration that is refused leaves none of them. The migration that adds the tables also gives each existing account the household it would have started with, using the account id as the household id. Signing in again reads the household; it never starts another.
3. **Messages** in `KungFood.Application/Households`, handled by `HouseholdHandlers`: `ResolveCaller(AccountId, HouseholdId)` gives a `Caller` or `NoSuchHousehold`; `ListHouseholds(AccountId)` gives an account's households, in a stable order; `GetHousehold(Caller)` gives the caller's household with its members, owners first. The port is `IHouseholdRepository` (`FindAsync(householdId)`, `IsMemberAsync(householdId, accountId)`, `ForAccountAsync(accountId)`).
4. **Endpoints**, in `HouseholdsController`: `GET /api/households` lists the signed-in account's households and `GET /api/households/{householdId}` reads one. A household the account is not in, or that does not exist, is 404 with `urn:kungfood:problem:no-such-household`. Inviting people is described under Invitations below; eaters under Eaters. There is no endpoint to create, rename or delete a household yet.
5. **Tests.** Specs cover registration starting the household, listing, resolving a caller and the refusals. The architecture tests above cover the scoping rule. The integration test registers two accounts and shows each sees only its own household through the API.

### Eaters

Built in issue 46. Terms are in the [glossary](../GLOSSARY.md).

1. **Model.** `Eater` (id, name, optional account id, dietary flags) and `DietaryFlag` in `KungFood.Domain/Eaters`. A fixed list of flags: Vegetarian, Vegan, Pescatarian, GlutenFree, DairyFree, EggFree, NutFree, PeanutFree, SoyFree, ShellfishFree, Halal, Kosher. `EaterRules.Roster` is everyone who eats in a household: its members first (owners first, as in the household), then the eaters with no login by name.
2. **Members are eaters without being added.** A member's eater id is their account id and their name is their display name, read from the household, so a member who joins appears at once and a renamed account follows. Only what a member cannot get from the household is stored: their dietary flags, as an entry keyed on the household and the account id, written the first time flags are set. An eater with no login is an entry with no account id. The table is `Eaters` (`HouseholdId`, `Id`, `Name`, `AccountId`, `DietaryFlags` as `text[]`), keyed on `HouseholdId` and `Id`, with a cascading foreign key to `Households`. The key includes the household, so an account in two households keeps separate flags in each.
3. **Messages** in `KungFood.Application/Eaters`, all household-scoped and handled by `EaterHandlers`: `ListEaters`, `GetEater`, `AddEater`, `UpdateEater` (replaces name and flags), `RemoveEater`. Refusals: `EaterNameMissing`, `EaterNameTooLong` (over 100 characters), `NoSuchEater`, `EaterIsAMember` (renaming a member, or removing one). Another household's eater is `NoSuchEater`, the same as one that does not exist. The port is `IEaterRepository` (`ListAsync`, `FindAsync`, `SaveAsync`, `RemoveAsync`, each taking the household id); it keeps only the entries, and the handler joins them to the household's members.
4. **Endpoints**, in `EatersController`, all under `/api/households/{householdId}/eaters` with the `HouseholdMember` policy: `GET` lists, `POST` adds (201 with a `Location`), `GET {eaterId}` reads, `PUT {eaterId}` replaces name and flags, `DELETE {eaterId}` removes (204). Problem types are in [doc/problems.md](../problems.md). The web screens for eaters are a separate issue.
5. **Not yet.** Verdicts per eater belong to the cook log. A member who leaves a household keeps a stale flags entry until there is a way to leave.
6. **Tests.** Specs cover adding a child, a joining member appearing, ordering, validation, member rules and keeping households apart. The integration tests drive the real endpoints, join the second account through a real invitation, and show another household gets 404 for every route.

### Recipes

Built in issue 111. Terms are in the [glossary](../GLOSSARY.md); the model is in [02-domain-model.md](02-domain-model.md).

1. **Model.** `Recipe` (id, title, created at, updated at, version, ingredient groups, step groups), `IngredientGroup`, `IngredientLine`, `StepGroup`, `Step` and `RecipeListing` in `KungFood.Domain/Recipes`, with limits in `RecipeRules`. Order is the order of the list. `Version` starts at 1 and goes up by one on every update; `UpdatedAt` equals `CreatedAt` until the first one. An `IngredientLine` always keeps its original `Text` as given; its optional `Quantity` is a `KungFood.Kitchen.Quantity` (the Domain may reference Kitchen, see [projects.md](../architecture/projects.md)): an exact amount, or an exact range such as 1-2 tbsp (equal bounds allowed). Only those two kinds are accepted and stored, and nothing is rounded; and its unit is a Kitchen unit. The food is plain text until the food master exists (#14), and the note is text.
2. **Messages** in `KungFood.Application/Recipes`, household-scoped and handled by `RecipesHandlers`: `CreateRecipe`, `UpdateRecipe`, `GetRecipe`, `ListRecipes`. The caller supplies the structured parts; nothing is parsed. `CreateRecipe` checks every part and refuses with `RecipeInvalid`, whose `Field` names the part (`title`, `ingredientGroups[0].lines[1].unit`, `stepGroups[1].steps[0]`): a missing title, blank line or step text, a part over its limit, an unknown unit, a unit with no quantity, a quantity or upper bound that is not a numerator of 0 or more over a denominator above 0, an upper bound below the lower one, or an upper bound with no lower one (`quantityTo`). Another household's recipe is `NoSuchRecipe`, the same as one that does not exist. The port is `IRecipeRepository` (`ListAsync`, `FindAsync`, `AddAsync`, `ReplaceAsync`, each taking the household id). Create and update share one checker, `RecipeBuilder`, so the rules are the same. `UpdateRecipe` replaces the title, groups, lines and steps in the order given and answers with the updated recipe. A group, line or step may carry the `id` of one in this recipe and then keeps it, even if it moves to another group or place (a line id may be given under any group; a step id under any step group); one without an `id` is new, and one the update leaves out is removed. An id that is not the recipe's own for that kind of part, or is used twice, is `RecipeInvalid` naming `...id`. A missing recipe or another household's is `NoSuchRecipe`. The check for concurrent edits is optimistic: the update names the `Version` it started from, and a different stored version is `RecipeChanged`. `ReplaceAsync` checks the version in the database too, so two editors that started from the same version cannot both win. Versions kept as history, step-to-ingredient links and food links are later issues.
3. **Storage.** Five tables in `KungFood.DataSources.Postgres/Recipes`: `Recipes`, `RecipeIngredientGroups`, `RecipeIngredientLines`, `RecipeStepGroups` and `RecipeSteps`, each keyed on `HouseholdId` and `Id`, with cascading composite foreign keys down the tree and a `Position` column for order. A quantity is two `numeric` columns, `QuantityNumerator` and `QuantityDenominator`, plus two more, `QuantityToNumerator` and `QuantityToDenominator`, set only for a range (a check constraint keeps the bounds ordered), plus the unit's code, so 1/3 is stored and read back as 1/3 and never as a float. `Recipes` also holds `UpdatedAt` and `Version`. An update runs in one transaction: `UPDATE Recipes ... WHERE Version = expected` (zero rows means refused), then the group, line, step group and step rows whose ids the recipe keeps are updated in place (new parent, new `Position`), the new ones are inserted and the ones left out are deleted, so a kept id is never recreated. Every table has the forced `household_isolation` policy ([ADR 0013](../decisions/0013-row-level-security.md)).
4. **Endpoints**, in `RecipesController`, under `/api/households/{householdId}/recipes` with the `HouseholdMember` policy: `GET` lists (id, title, created at, by title), `POST` creates (201 with a `Location`), `GET {recipeId}` reads the whole tree, `PUT {recipeId}` updates it (200 with the updated recipe; the body is the `version` it started from, the title, and groups, lines and steps that each may carry an `id`). A stale `version` is `urn:kungfood:problem:recipe-changed` (409). A refused recipe is `urn:kungfood:problem:recipe-invalid` (400) with a `field` member; see [doc/problems.md](../problems.md). A quantity travels as `{ numerator, denominator }`, with `quantityTo` of the same shape as the upper bound of a range.
5. **Not yet.** Food links and a parser.
6. **Tests.** Specs cover order, original text, an exact third, refusals that name the field and keeping households apart. Integration tests cover the Postgres round trip, the second household and the endpoints.
7. **History** (issue 118, [ADR 0017](../decisions/0017-recipe-versions-as-snapshots.md)). Every save is a version. `RecipeVersions` (primary key recipe id and version; household id, the account that saved it, when, and the recipe's content as a `jsonb` snapshot) is written in the same transaction as the recipe: `IRecipeRepository.AddAsync` and `ReplaceAsync` take who saved it, so a save cannot skip its version. The snapshot holds the title, groups, lines and steps with their ids, and quantities as decimal strings of numerator and denominator, so a numerator beyond a `long` survives. `ListRecipeVersions` (the handler looks up each saver's display name through `IAccountRepository`, so the data source never needs more than an account id), `CompareRecipeVersions` and `RestoreRecipeVersion` are handled by `RecipesHandlers`. `RecipeDiff.Between` (domain, pure) matches groups, lines and steps by id and returns typed `RecipeChange`s: title changed; group added, removed, renamed; line added, removed, moved, amount, food, note or text changed; step added, removed, moved, text changed; parts reordered. It compares quantities for equality only. A restore takes the version to restore and the version the caller last saw (a different stored version is `recipe-changed`, 409), rebuilds the recipe from the snapshot with the snapshot's ids, keeps `CreatedAt`, and saves it as `Version + 1`. A missing version is `no-such-recipe-version` (404). Endpoints on `RecipesController`, same policy: `GET .../{recipeId}/versions`, `GET .../{recipeId}/versions/{version}/changes?since={other}` and `POST .../{recipeId}/versions/{version}/restore` with `{ version }`. The changes travel as `RecipeChangeDetail`: a `kind` and the members that kind uses (`line` and `previousLine` as ordinary exact line details, group names, `step`, `part`). A recipe saved before history was kept has an empty list, not an error.
8. **Step links** (issue 117, [ADR 0019](../decisions/0019-step-ingredient-links.md)). A `Step` is `(Id, Text, Links)`; an `IngredientLink` is `(LineId, Start, Length)`, a span of the plain text in UTF-16 code units, ordered by `Start`, inside the text, at least one long and not overlapping another. The line must belong to the same recipe, as the recipe will be after the save; otherwise `RecipeInvalid` names `stepGroups[0].steps[1].links[0].lineId` (or `.start`, `.length`). A write names a link's line by exactly one of `lineId` (a line the recipe has) or `lineRef` (the `ref` of a line in the same request, unique within it; `RecipeIdentities` resolves it to the id issued for that line). Create sends steps as `{ text, links }`; a read returns `links: [{ lineId, start, length }]` on every step, empty when none. Storage is `StepIngredientLinks` (household id, step id, start, length, line id) with cascading composite foreign keys to the step and to the line, so deleting a line drops its links and leaves the text; the table has the forced `household_isolation` policy. Version snapshots hold the links; a snapshot saved before them reads as no links, and restoring a version restores its links. `RecipeDiff` reports `StepLinksChanged`.
9. **Provenance** (issue 134, [ADR 0024](../decisions/0024-saving-an-import-with-provenance.md)). `CreateRecipe` takes an optional import id. With it the handler checks the import is the household's, drafted and not yet saved (`NoSuchImport`, `ImportHasNoDraft`, `ImportAlreadySaved`; problem types in [problems.md](../problems.md)), builds the recipe from what the member sent, stamps a `RecipeProvenance` from the import's snapshot and draft (final address, method, import id, fetch time, `IngredientLineParser.Version`), claims the import with `MarkSavedAsync` and adds the recipe. Provenance is five nullable columns on `Recipes`; `ReplaceAsync` never writes them, an update and a restore carry it over, and it is not in a version snapshot or a diff. `RecipeDetail.provenance` is null for a recipe written by hand.

### Invitations

Built in issue 47. Terms are in the [glossary](../GLOSSARY.md); the decisions are in [ADR 0014](../decisions/0014-invitations.md).

1. **Own slice.** `Invitation` (id, household id, created by, created at, expires at), `IssuedInvitation` (the invitation and its plain token), `InvitationAcceptance` and `InvitationRules` in `KungFood.Domain/Invitations`; messages in `KungFood.Application/Invitations`; `InvitationHandlers`; port `IInvitationRepository`; table `Invitations`.
2. **Lifetime.** Seven days, the named constant `InvitationRules.Lifetime`. The plans give none. An invitation is open while it is unused, not revoked and before its expiry.
3. **Token.** 32 bytes from `RandomNumberGenerator`, base64url without padding (43 characters, 256 bits). The response to creating an invitation carries it once; only its SHA-256 is stored, and nothing logs it. There is no link yet: the web app will build one from the token, and the accept call takes the token in the body so it never lands in a URL log.
4. **Messages.** `CreateInvitation`, `ListInvitations` and `RevokeInvitation` carry a `Caller`. Each is refused with `NotAnOwner` unless the caller is an owner of the household (`Household.IsOwnedBy`). `RevokeInvitation` of an invitation that is not open is `NoSuchInvitation`. `AcceptInvitation(AccountId, Token)` has no caller, because the account is not a member yet; it is listed in the allow-list with `IInvitationRepository.AcceptAsync`.
5. **Accepting.** An unknown, expired, used or revoked token, or text that cannot be a token, is `InvitationNotUsable`, one response for all of them. Otherwise the account becomes a Member and the household is returned. An account that already belongs gets the household back with its role unchanged and the invitation left open, so a retry or a second click is harmless and an owner is never demoted. `AcceptAsync` claims the invitation with a conditional `UPDATE` inside one transaction, so of two simultaneous accepts one wins and the other finds nothing open.
6. **Endpoints.** `POST /api/households/{householdId}/invitations` (201, `HouseholdMember` policy, owner only), `GET` the same path lists open invitations without tokens, `DELETE .../{invitationId}` revokes (204), all in `HouseholdInvitationsController`. `POST /api/invitations/accept` with `{ "token": ... }` (200 with the household, `SignedIn` policy) is in `InvitationsController`. Problem types: `owner-only` (403), `no-such-invitation` (404), `invitation-not-usable` (404); see [doc/problems.md](../problems.md). The web screens are a separate issue.
7. **Time** comes from `TimeProvider`, registered by `AddKungFoodInteractors`; specs replace it with a clock they move.
8. **Tests.** Specs cover creating, the owner rule, listing, revoking, accepting, expiry at the boundary, single use, the identical refusals and an account that already belongs. The integration tests drive the real endpoints with two or more signed-in accounts, include eight accounts racing for one token, and check that the database holds only the hash. `InvitationsUnderRowLevelSecurity` shows what a token hash alone does and does not allow.

## Frontend

Decided 2026-12-06: Vue. See [ADR 0003](../decisions/0003-vue-frontend.md) and the [spike results](../research/09-frontend-spike-results.md).

| Concern | Choice |
|---|---|
| Framework | Vue 3.5 (stable, not Vapor), TypeScript strict, plain Vite single-page app. Not Nuxt: we have our own API and do not need its server. |
| UI library | Nuxt UI 4 (MIT, Tailwind CSS v4), themed with the tokens in [07](07-ux-design.md) |
| Routing and state | vue-router, Pinia |
| Offline | vite-plugin-pwa (Workbox) |
| Drag and drop | vue-draggable-plus (SortableJS), with our own keyboard moves |
| API client | Generated from `src/web/openapi.json` by Hey API into `src/api/generated/` ([ADR 0009](../decisions/0009-generated-api-client.md)). No hand-written request types. |
| Tests | Vitest for stores, the TypeScript Kitchen port and components (`@vue/test-utils` in jsdom); Playwright for browser flows, driven from `tests/KungFood.Acceptance` in .NET rather than from the web app |

The app lives in `src/web/` (npm, committed lockfile). Feature code sits in `src/features/` and `src/pages/`. Nuxt UI is imported only in `src/ui/`, where we wrap it; ESLint fails any import of `@nuxt/ui` elsewhere, and Nuxt UI's component auto-import is switched off for our own files, so `<UButton>` in a feature template is a lint error too. `npm run lint:rule-check` proves the rule still fires.

**Sign-in screens** (issue 66). `src/features/session/` holds the session store (`useSessionStore`), the route guard (`installSessionGuard`) and the WebAuthn conversion (`passkeys.ts`); `pages/SignInPage.vue` and `pages/RegisterPage.vue` are the two screens, and `layout/AccountLink.vue` links to the account page (the You tab on phones, the account row in the sidebar); Sign out is on that page.

1. **What the screens do.** Register takes an email and a display name, then asks the browser for a passkey. Sign in is one button: the passkey is discoverable, so no email is typed. Sign out ends the session and returns to sign-in. Google sign-in (issue 43) adds **Continue with Google** to both screens when `GET /api/auth/providers` says Google is set up (nothing is shown while that is unknown or the request fails). It is a plain link, a top-level navigation to `/api/auth/google/sign-in?returnUrl=<path>` carrying the page the guard was sending the person to, and only a local path is carried. The button is text only, in the secondary style: Google's branding guidance asks for its logo, and no logo is bundled because none has been sourced under a licence we can state. A refusal comes back as `/sign-in?problem=<slug>`; the page shows its own words for the five known slugs, focuses the message, and ignores any other. **Your account** (`/account`, from the You tab or the sidebar account row) lists the passkey count and whether Google is linked, offers **Link Google** (a navigation to `/api/auth/google/link?returnUrl=%2Faccount%3Flinked%3Dgoogle`) and shows the success or refusal on return. There is no unlinking.
2. **Session store.** It asks `GET /api/auth/me` once at start (and so on a hard reload) and holds `unknown`, `signedIn`, `signedOut` or `unreachable`. The API client tells it when any later call answers 401, and it becomes `signedOut`; the guard then sends the person to sign-in and back to the page they were on.
3. **Guard.** Every route needs a session except those marked `meta.public` (sign-in, register and the dev-only gallery). A signed-out visitor is sent to `/sign-in?redirect=<where they were going>`, and after signing in or registering goes there; the return address must be a path inside the app and never an entry page. A signed-in person who opens sign-in or register is sent on. After an explicit sign-out the person lands on a plain `/sign-in`. Sign-in and register render without the navigation.
4. **WebAuthn.** The server's JSON options go through `PublicKeyCredential.parseCreationOptionsFromJSON` and `parseRequestOptionsFromJSON`, and the credential comes back through `toJSON()`. Where a browser lacks them, a small base64url conversion does the same. No dependency was added. The finish endpoints take the credential as a JSON body, declared in `openapi.json` so the generated client sends it.
5. **Failures are plain words.** No passkey support, a cancelled or timed-out prompt, a device that already holds a passkey, and a request that cannot reach the API each have a local message. An API refusal shows its problem `detail`; `email-taken`, `email-invalid` and the display-name problems are shown on their field, and focus moves to the first invalid field, or to the alert when no field is at fault.
6. **Offline.** The shell is precached, so `/sign-in` and the app open offline. Asking the API gives up after 5 seconds, so nothing waits forever. If the session cannot be checked and this device last had a signed-in session (a `kf-signed-in` flag in `localStorage`, holding no personal data), protected routes still open and the app carries on with what it has; it asks again when the browser says it is online, and a session that turns out to have ended sends the person to sign-in. If the session cannot be checked and the device was not signed in, a protected route sends the visitor to sign-in, which says "You are offline" and that signing in needs a connection. Signing in and registering cannot work offline. Recipes read from the API are kept for offline reading in IndexedDB (issue 113): the household id, the recipe list and each recipe opened. One account's data is held at a time, cleared on sign-out and on a 401, and replaced when another account signs in; the `kf-signed-in` flag only avoids showing a signed-in user a sign-in wall in a kitchen with no signal. The write queue and sync are still a later issue.

**Icons are bundled, never fetched.** The app makes no request to an icon service and works offline. Nuxt UI's Vite plugin bundles the icons listed in `src/ui/icons.ts` plus its own default icons (chevrons, check, close, loading and so on), read from the installed package at build time, so an upgrade brings its new defaults along. The data comes from `@iconify-json/lucide`, and only the listed icons ship, not the whole set. Nuxt UI renders through `@iconify/vue`; `vite.config.ts` aliases that to the offline build (`src/ui/iconifyOffline.ts`), which has no code to call an API, so a missing icon renders nothing instead of triggering a request. Feature code never names a collection or imports Iconify (ESLint fails `@iconify/*` and `@iconify-json/*` outside `src/ui/`). It uses `AppIcon`, or the `icon` prop on our wrappers, whose type is the list in `icons.ts`, so an unknown name is a type error.

**The shell is installable and loads offline** ([ADR 0011](../decisions/0011-pwa-shell.md)). `vite-plugin-pwa` writes a manifest (name, standalone display, theme colours from the tokens, 192 and 512 icons) and a Workbox worker that precaches the build: HTML, scripts, styles, fonts, icons. Navigations fall back to `index.html`; `/api/` is never served from a service worker cache; per-user data the app has read is kept in IndexedDB as described under Offline. A new version waits until the person accepts `UpdatePrompt` (built from `AppButton`). `npm run check:pwa` fails the build without a valid manifest or a worker that precaches the shell.

To add an icon, add `'lucide:<name>'` to `appIcons` in `src/ui/icons.ts`. A name that is not in the Lucide set fails the build.

`npm run build` runs `scripts/verify-icons.mjs` and the type check first. The script fails the build if a name in `icons.ts` is not in the collection, if a Nuxt UI default icon is not bundled, or if any `lucide:` or `i-lucide-` name in `src/` is not bundled. `npm run check:icons` proves each of those fails on bad input and, after a build, that `dist/` names no icon service and holds no Iconify loader code. It cannot catch icon names built at run time, names from other collections used in strings (only `lucide` is scanned), or icons that only a particular Nuxt UI component asks for outside its default set.

### App shell

`src/layout/AppShell.vue` holds the skip link, the one `nav` landmark, `main` and the router view. Its arrangement follows the window: at 64 rem and wider the navigation is a left sidebar, below that a bottom bar padded for `env(safe-area-inset-*)` (the page sets `viewport-fit=cover`). Only one of the two is rendered, chosen by `matchMedia` in `useMediaQuery`, so assistive technology sees a single navigation. The destinations (Recipes, Plan, Pantry, List) are in `src/layout/navItems.ts`. Routes `/recipes`, `/plan`, `/pantry` and `/list` are placeholder pages; `/` redirects to `/recipes`, and `/recipes/:recipeId` shows the three-panel recipe layout with no data yet. Inside a page, `AppPanels` measures its own box with a `ResizeObserver` (`useContainerWidth`), so it adapts to the room the shell leaves it rather than to the window. Pages do not render their own `main`.

### Wrappers

The wrappers in `src/web/src/ui/` are `AppButton`, `AppField`, `AppSegmentedControl`, `AppChip`, `AppTabs` and `AppSheet` (plus `AppIcon`, `AppAccordion` and `AppRoot`). Each wraps one Nuxt UI component: Button, FormField with Input, RadioGroup, Badge, Tabs and Slideover (a bottom sheet). Slideover is used rather than Drawer because Drawer's underlying library blocks auto-focus, so keyboard focus stayed behind the overlay.

Two more wrappers serve the app shell: `AppNavItem` (a router link with an icon and label that sets `aria-current="page"` on its destination and on pages beneath it) and `AppPanels` (columns when its own container is wide enough, tabs when it is not). Both are in the `/ui` gallery.

A wrapper exposes only the props, events and slots the app needs now, with its own types (for example `AppButton` takes `variant: 'primary' | 'secondary' | 'quiet'`, not Nuxt UI's colour and variant pair). It never re-exports Nuxt UI's prop surface. Need something new? Add it to the wrapper, with a test.

To add a wrapper:

1. Create `src/ui/App<Name>.vue`, import the Nuxt UI component by path, and give it a small typed API. Icons use `AppIconName`.
2. Make it at least 44 px high and wide if it is interactive (`min-h-11 min-w-11`).
3. Style with theme tokens and Tailwind utilities, never hex values. Do not set a focus style; the shared ring in `theme.css` covers it.
4. Add a `*.test.ts` beside it that checks behaviour through the rendered DOM (roles, labels, attributes, emitted `v-model` updates).
5. Add it to the gallery at `/ui` (`src/pages/UiGalleryPage.vue`). The route exists only in the dev server (`import.meta.env.DEV`), so the production bundle has neither the page nor the route.

`AppField` puts `data-testid` on the `<input>` itself and nowhere else, which closes known gap 6 below for text fields. `npm run test` runs Vitest with `@vue/test-utils` in jsdom. jsdom has no layout, so touch-target sizes and focus-ring visibility are checked in a real browser (automated in issue 67).

### What this changes on the backend

1. `KungFood.Web` becomes an API host: HTTP API, MCP endpoint, OAuth server. It serves the built Vue app from its web root in production. Any path that is not a file, an endpoint or under `/api`, `/openapi` or `/scalar` gets `index.html`, so deep links reach the router. Unknown `/api/*` paths return 404. `dotnet publish` runs `npm ci` and `npm run build` in `src/web` and publishes the output as `wwwroot`; a plain `dotnet build` never runs npm.
2. `KungFood.Contracts` stays as the request and response types the OpenAPI document is generated from.
3. Public share pages (a shared recipe or cookbook) are rendered by the API host as plain HTML with link-preview metadata, so they work without JavaScript and unfurl in messages. Everything behind sign-in is the Vue app.
4. Under Aspire, the AppHost starts the Vite dev server (resource `web`) alongside the API, so `aspire run` still starts everything. Aspire gives Vite its port and the API address; Vite proxies `/api` to that address, so the browser stays on one origin and the app calls relative `/api/...` URLs.

### The Kitchen engine in the browser

Cook mode must scale and convert offline, so the engine has to run in the browser. Choosing Vue gives up running the C# engine there unchanged.

Decision: the C# `KungFood.Kitchen` is the authority, and a TypeScript port lives in the web app. Both are held to the same golden tables and the same generated property-test cases, kept as shared fixture files that both test suites read. A change to rounding behaviour is a change to the fixtures first.

Built in issue 56: the port is `src/web/src/kitchen/`, pure functions over exact `bigint` ratios with no Vue or Nuxt UI imports. The fixtures live once, in `src/fixtures/kitchen/`; `tests/KungFood.Kitchen.Tests` copies them to its output and `src/web/src/kitchen/fixtures.test.ts` reads them from the folder. CI runs both (`Kitchen tests` and `Web checks`), so a row changed for one implementation fails the other. The port covers display scaling (scale, convert, round, render text); parsing and recipe-level maths are not ported.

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
5. **Acceptance specs in Gherkin are few** and cover journeys: import a recipe, plan a week, cook from a phone. The Given/When/Then scenarios in each plan document seed these. `tests/KungFood.Acceptance` runs them with Reqnroll.TUnit and Playwright for .NET against the system the AppHost starts; the first journey is creating an account with a passkey, signing out and signing back in (issue 67). Each scenario gets a fresh Chromium profile with a virtual authenticator, and the steps go through screen drivers, never raw selectors.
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
| Web checks | in `src/web`: `npm ci`, `lint`, `lint:rule-check`, `typecheck`, `build`, `check:tokens`, `check:contrast`, `check:icons`, `test`. Vitest writes a JUnit report (`src/web/test-results/vitest.junit.xml`); the job summarises it and uploads it as an artifact |
| Acceptance journey | `tests/KungFood.Acceptance`: the AppHost starts the system, Playwright drives Chromium through the journey. The job also installs Node packages and Chromium (cached in `~/.cache/ms-playwright`), summarises the TRX and uploads `TestResults/`, which holds a trace and screenshot of each failed scenario |

Each test job builds for itself, so a failing tier never hides behind another. When a test fails, TUnit writes the failing test names and messages to the job summary, and the job uploads its TRX and HTML reports as an artifact. The SDK version comes from `global.json`, Node is 26, and NuGet and npm downloads are cached. Branch protection is a repository setting and is not part of the workflow.

## Agent context

The goal is that an agent can find what it needs without loading everything.

1. `CLAUDE.md` at the root stays under about 60 lines: what the project is, commands, the hard rules, and a map of where to look.
2. `doc/architecture/` holds the living diagram and one short page per module, updated in the same change that alters the module.
3. `doc/plans/` holds intent. `doc/research/` holds evidence. `doc/decisions/` holds ADRs, one decision per file.
4. Each module folder gets a short `README.md` covering its purpose, ports and invariants, so context loads with the code being edited.
5. A glossary (`doc/GLOSSARY.md`) fixes the vocabulary: household, eater, food, ingredient line, proposal, cook log.
6. **Model use rule:** research, bulk reading, drafting from a clear brief and mechanical edits go to cheaper models as sub-agents. The expensive model does architecture, synthesis and review.

## Answered in Phase 0

The three technical checks ran on 2026-12-07 (issue 2). Each has a dated Check results section in its ADR.

1. **Wolverine on .NET 11: pass.** 6.67.1 (net10.0 assets) runs on net11.0 with EF Core 11, the transactional middleware and the durable Postgres outbox: data and follow-up commit together, roll back together, and a scheduled message survives a host restart. Caveats: the Roslyn compiler is a separate package, and the first command in a fresh process pays for compiling handler code. The fallback (Mediator and a jobs table) was not adopted. [ADR 0001](../decisions/0001-wolverine-for-messaging.md).
2. **Aspire testing with TUnit: pass.** One AppHost is shared per test session in the integration and acceptance tiers, locally and in CI. Start-up to a ready system is a median 12.57 s for the integration session and 12.53 s for the acceptance session on an Apple M1 Max with images already pulled, then about 13 to 17 s of teardown. In CI the integration job's test run is a median 73.7 s over 12 runs and the acceptance job's 62.1 s over 4 runs; the start-up share in CI was not separable from the logs. [ADR 0016](../decisions/0016-aspire-testing-starts-the-system.md).
3. **Meziantou.Framework.Imaging: pass, on fixtures that are not real iPhone captures.** 1.2.24 decodes HEIC, orients, resizes and encodes AVIF and WebP; four AVIF variants of a 12 MP photo take about 3.2 s on one core, and oversized input is refused from its header before any decode. NetVips stays the fallback and was not needed. [ADR 0002](../decisions/0002-managed-image-processing.md).

## Open questions

1. A genuine iPhone photo (HDR gain map, Live Photo still, Display P3, the camera's own rotation) has not been run through the image processor. It needs a photo from the owner, a new fixture and a re-run of the contract. It closes the last gap in [ADR 0002](../decisions/0002-managed-image-processing.md).
2. Wolverine 7.0 is a release candidate. Move to it when stable, and try pre-generated handler code (`TypeLoadMode.Static`) to remove the first-command compile cost. Neither is needed to ship. [ADR 0001](../decisions/0001-wolverine-for-messaging.md).
3. CI start-up of the AppHost is not measured on its own. Writing the existing start-up stopwatch to the job summary would give it; do that if CI time becomes a problem. [ADR 0016](../decisions/0016-aspire-testing-starts-the-system.md).
4. OpenIddict has no built-in Client ID Metadata Document support; we would write it. This is security-critical code against a moving spec. See [05](05-ai-mcp-and-planning.md).
5. Hosting target (Azure, Fly, a home server) is undecided and affects which Postgres extensions are available.
