# Architecture overview

The shape of the system: its layers, how a request flows, and the mechanisms every change meets. This page changes only when that shape or a rule changes, never for a feature ([hard rule 6](../../CLAUDE.md#hard-rules)).

| Need | Read |
|---|---|
| What is built and what is not | [the roadmap](../plans/08-roadmap.md) |
| The rules of one slice | `src/KungFood.Interactors/<Slice>/README.md` |
| The rules of one project | the `README.md` in its folder |
| Every project reference | [projects.md](projects.md) |
| Why the layout is this way | [ADR 0004](../decisions/0004-ports-and-adapters-layout.md), [the architecture plan](../plans/01-architecture.md) |

```mermaid
flowchart LR
    subgraph Driving["Ways in"]
        UI["Vue web app (src/web)<br/>PWA, works offline"]
        API["Web: controllers"]
        MCP["Web: MCP server, /mcp"]
        HUB["SignalR hub<br/>notices out only"]
    end

    BUS{{"Wolverine bus<br/>commands, queries,<br/>durable background messages"}}

    subgraph Core["Core"]
        direction TB
        INT["Interactors, one handler class per slice:<br/>AccessTokens, Accounts, Archives, Calendar,<br/>CookLog, CookbookSharing, Cookbooks, Eaters, Export,<br/>Foods, Households, Imports, Invitations, Models,<br/>Planning, RecipePhotos, Recipes, Shopping"]
        APP["Application<br/>commands, queries, refusals"]
        DOM["Domain<br/>aggregates and pure rules"]
        KIT["Kitchen<br/>quantities, scaling, rounding,<br/>line parsing, food weights"]
        PORTS["Repositories<br/>the ports, interfaces only"]
        INT --> APP
        INT --> DOM
        INT --> KIT
        INT --> PORTS
    end

    subgraph Driven["Ways out (src/DataSources)"]
        PG[("Postgres<br/>EF Core, full-text, trigram")]
        S3[("S3<br/>blob store")]
        IMG["Imaging<br/>HEIC, JPEG, AVIF, WebP"]
        DOCS["Documents<br/>PDF and Word text"]
        PAGES["PageFetcher, RecipePages, YtDlp<br/>guarded HTTP, page and video readers"]
        LLM["Models, Models.Bedrock,<br/>Models.Anthropic, Models.OpenAI"]
        SR["SignalR<br/>household notices"]
    end

    UI -- "HTTP, generated client" --> API
    API --> BUS
    MCP --> BUS
    BUS --> INT
    PORTS --> PG
    PORTS --> S3
    PORTS --> IMG
    PORTS --> DOCS
    PORTS --> PAGES
    PORTS --> LLM
    PORTS --> SR
    SR --> HUB
    HUB -. "changed" .-> UI
    KIT -. "TypeScript port, same golden fixtures" .-> UI
```

`KungFood.Web` is the only host of the API: it holds the controllers, the MCP server and the composition root. `KungFood.Migrator` applies migrations and loads the food catalogue. `KungFood.AppHost` starts everything. `KungFood.Contracts` holds the API's request and response types. The app is also its own OAuth authorization server ([ADR 0080](../decisions/0080-oauth-authorization-server.md)): OpenIddict runs in `KungFood.Web` on pass-through endpoints, its stores are tables in the Postgres data source, and every decision that is ours goes through the bus like any other.

## Rules

1. Dependencies point inward: Domain ← Application and Repositories ← Interactors ← Web. The core references no data source, and a data source references only Domain, Kitchen and Repositories. `DependencyRules` in `tests/KungFood.Architecture.Tests` is the allow-list.
2. A request flows: controller or MCP tool, `IMessageBus`, a `Handle` in `KungFood.Interactors`, a port in `KungFood.Repositories`, its adapter in `src/DataSources`.
3. Transports hold no logic: map, send through the bus, map back.
4. A slice has one `[WolverineHandler]` class, `<Slice>Handlers`, with one `Handle` per message. Its messages are in `KungFood.Application/<Slice>/`.
5. Handlers reach the outside world only through ports. Time comes from an injected `TimeProvider`.
6. One library per data source type, `src/DataSources/KungFood.DataSources.<Type>`, with `internal sealed` adapters and one `AddKungFood<Type>` method. Only `Program.cs` in Web names a data source.
7. Domain and Kitchen do no IO. A decision that can be a pure rule lives there, not in a handler.
8. Kitchen is the authority for quantity maths. The TypeScript port in `src/web/src/kitchen/` passes the same fixtures in `src/fixtures/kitchen/`; CI runs both.
9. Derived facts are not stored on a recipe: a food match, an estimated weight and a cook log summary are worked out on each read.

## Household scoping

Every command and query is scoped to a household ([ADR 0007](../decisions/0007-household-scoping.md)). A message carries a `Caller` (account and household) that only `ResolveCaller` can make for a member, and a port method takes `householdId`. A message or port method that works outside a household is listed with a reason in `HouseholdScopeAllowList.cs`; `HouseholdScopeRules` fails on one that is neither scoped nor listed, and on a stale entry. Ports that only transform bytes or text (image processor, page reader, document text, model gateway) are exempt for that reason.

The Postgres data source keeps households apart itself, with no row-level security ([ADR 0065](../decisions/0065-household-scoping-without-row-level-security.md)). The context has a current household that each repository method sets from the `householdId` it receives; a query filter on every household entity reads it, and `SaveChanges` refuses a row of another household. Raw SQL names `"HouseholdId"` itself, and `HouseholdScopeGuard` in the integration tests fails on an entity with no filter and on a raw statement that does not. The five flows that find a row before a household is known (an account's memberships; an invitation, a calendar feed and an access token, each by a stored hash; a cookbook share, by a stored hash or by the household that reads it) ignore the filter by name. The application connects as `kungfood_app`, which owns nothing; the migrator owns the tables. Shared reference data (the food catalogue) has no household and is read-only for the app role.

Files go through `IBlobStore` ([ADR 0008](../decisions/0008-s3-emulator-and-blob-keys.md)): every call takes the household, the adapter composes the key, and another household's blob reads as absent. The API never serves a blob address; it streams the bytes under a policy.

## Refusals and problems

A use case that says no returns a FluentResults `Result` carrying its own `Error` class from `KungFood.Application`. Web maps each one to a problem details body, and each problem type is in the problems list ([doc/problems.md](../problems.md)); `ProblemRules` fails on a refusal with no problem. A port refuses by result, not by exception.

## Authorization

Access checks at the HTTP edge are ASP.NET Core policies, named by a constant and applied with `[Authorize(Policy = ...)]`. Every action names one or `[AllowAnonymous]` (`TransportRules`).

1. `SignedIn`: an account, no household.
2. `HouseholdMember`: every action in a household route. Its handler asks the bus `ResolveCaller` and hands the `Caller` to the action, so no controller resolves one and the decision stays in an interactor.
3. `McpAccess` and its permission policies: `/mcp` only, through the `AccessToken` bearer scheme. The session cookie never authenticates `/mcp`.

The passkey ceremony is the one exception to rule 3: it stays in `AuthController` because Identity binds it to the request's cookies, over a store that sends everything through the bus ([ADR 0006](../decisions/0006-identity-stays-in-the-transport.md)). Any write route needs the `X-KF-Request` header.

## Message bus and background work

`AddKungFoodInteractors` registers Wolverine and discovers the handlers; the Postgres data source adds the message store, so Interactors never sees EF Core ([ADR 0001](../decisions/0001-wolverine-for-messaging.md)). Production runs Wolverine from pre-generated handler code, written and published by `Generate-Code` and `Publish-Web` ([ADR 0066](../decisions/0066-pre-generated-handler-code-in-production.md)). Local queues are durable (`UseDurableLocalQueues`): a message a handler returns or publishes is kept in the inbox and delivered again after a restart. So:

1. Background work is a message, started by the command that records the work as queued.
2. A background handler is safe to deliver twice: it checks the stored state first and does nothing when the work is already done or no longer wanted.
3. Two stores (Postgres and the blob store, or two repositories) do not share a transaction. Order the writes so that running the command again finishes the job, and log a blob that could not be removed.

## Models

A handler never calls `IModelGateway` ([ADR 0023](../decisions/0023-model-gateway.md)) directly. It takes `ModelCaller` (`KungFood.Interactors/Models`), which enforces the household's monthly cap, records each call's cost and turns failures into refusals. Code reads first and a model fills only gaps; what a model gave is marked and saved only after a member confirms it; a model never does quantity arithmetic (hard rule 3).

## Live notices

After a kept change a handler calls the port `IHouseholdNotices` with the entity and its new version ([ADR 0049](../decisions/0049-live-shopping-list.md)). The SignalR adapter sends only that notice to the household's group, and each device reads the data again through the API. The hub has no client-callable methods and carries the `HouseholdMember` policy. One instance, in-memory SignalR, no backplane.

## Web app

The rules are in [the web README](../../src/web/README.md). What every change must know:

1. It is a PWA ([ADR 0011](../decisions/0011-pwa-shell.md)): the service worker precaches the shell, never caches `/api/`, and waits for the person to accept an update. The API host serves `sw.js` and the manifest as static files beside `index.html`.
2. Feature code calls the API only through the generated client (`@/api`) and uses our `ui/` wrappers.
3. Offline reading is the app's own IndexedDB store of what the person has read. It holds one account's data and is cleared on sign-out, on a 401 and when another account signs in.
4. A feature is online only unless its slice says otherwise. An offline change is an ordered queue on the device whose entries are safe to send twice ([ADR 0050](../decisions/0050-offline-shopping-list.md)).
5. Amounts cross the API exactly (fractions as `BigInt` ratios) and are rounded only when shown. A per-device choice such as scale or units is kept in `localStorage`.
6. The session store learns who is signed in from `GET /api/auth/me`; a router guard sends a signed-out visitor to `/sign-in`.

## Tests

The tiers are in [tests/README.md](../../tests/README.md). Specs test the domain's pure rules, use cases run on real Postgres in Integration, and a port's contract tests run against the real adapter. `tests/KungFood.Acceptance` walks the journeys end to end: the AppHost starts the system and Playwright drives Chromium with a virtual passkey. It references only the AppHost and never reads the database.
