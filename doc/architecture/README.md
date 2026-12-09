# Architecture overview

Living document. Update it in the same change that alters the structure it describes. Rationale is in [../plans/01-architecture.md](../plans/01-architecture.md).

Current state: solution skeleton plus a minimal Vue app in `src/web/` started by the AppHost and served by the API host in production. Sign-in with a passkey or with Google, and a cookie session, exist, and each new account owns a household that every command and query is scoped to, a household lists its eaters: members plus eaters with no login, an owner invites people to it with an expiring single-use link, and a household keeps recipes (title, ingredient groups and lines, step groups and steps) that the API creates, updates, reads, lists and keeps the history of (every save is a version that can be read about and restored; see Auth, Households, Eaters, Invitations and Recipes in the architecture plan). A member can start an import from a web address: the server records it, fetches the page in the background behind address guards and keeps the raw page as a snapshot, reads the recipe the page publishes in structured data into a draft whose ingredient lines are parsed and whose original text is kept, and the import's status and draft can be read (issues 131 to 133). The web app has an import screen where the member reviews the draft beside the page and saves it as a recipe that records where it came from (issue 134), and can undo the import later (issue 135). Everything else in the diagram below is still planned. [projects.md](projects.md) shows what exists.

```mermaid
flowchart LR
    subgraph Driving["Ways in (driving adapters)"]
        UI["Vue web app<br/>installable, works offline"]
        API["HTTP API"]
        MCP["MCP server<br/>Claude, ChatGPT"]
        JOBS["Background jobs"]
    end

    MED{{"Wolverine bus<br/>commands, queries, durable jobs"}}

    subgraph Core["Application core"]
        direction TB
        APP["Application<br/>commands, queries, refusals"]
        INT["Interactors<br/>one handler class per slice:<br/>Recipes, Import, Planning,<br/>Pantry, Shopping, Households, Eaters,<br/>Invitations"]
        DOM["Domain<br/>Recipe, Food, Plan, Proposal"]
        KIT["Kitchen engine<br/>quantities, scaling, rounding, line parsing"]
        PORTS["Repositories<br/>the ports, interfaces only"]
        INT --> APP
        INT --> DOM
        INT --> KIT
        INT --> PORTS
    end

    subgraph Driven["Ways out (data sources, src/DataSources)"]
        PG[("PostgreSQL<br/>FTS, trigram, pgvector")]
        BLOB[("Blob store<br/>S3 compatible (DataSources.S3)")]
        IMG["Image codecs<br/>HEIC, AVIF, WebP (DataSources.Imaging)"]
        LLM["Model providers<br/>Bedrock, Anthropic, OpenAI, OpenRouter, Ollama (DataSources.Models*)"]
        FETCH["Page fetchers<br/>guarded HTTP (DataSources.PageFetcher), Playwright later"]
        EXT["Google Drive, CalDAV,<br/>webhooks, barcode lookups"]
    end

    UI --> API
    API --> MED
    MCP --> MED
    JOBS --> MED
    MED --> INT
    PORTS --> PG
    PORTS --> BLOB
    PORTS --> IMG
    PORTS --> LLM
    PORTS --> FETCH
    PORTS --> EXT
    KIT -. "TypeScript port, same golden tables" .-> UI
```

The TypeScript port is `src/web/src/kitchen/`. Both test suites read the one set of fixtures in `src/fixtures/kitchen/`, and CI runs both. The engine also parses an ingredient line (`IngredientLineParser`) into a quantity, unit, food and note without AI or network; its rows are in `src/fixtures/kitchen/parse/`.

The web app is a PWA ([ADR 0011](../decisions/0011-pwa-shell.md)): a Workbox service worker precaches the built shell, fonts and icons so it opens offline after one visit, never caches `/api/` in the service worker (recipe reads are kept in IndexedDB by the app instead, see below), and waits for the person to accept an update. The API host serves `sw.js` and the manifest as static files beside `index.html`.

The web app has sign-in screens: register with a passkey, sign in, sign out. A Pinia session store learns who is signed in from `GET /api/auth/me`, and a router guard sends a signed-out visitor to `/sign-in` and back to the page they wanted. Offline, a device that was signed in keeps working and anyone else is sent to a sign-in screen that says it is offline. With Google set up, the sign-in and register screens offer Continue with Google, and a Your account page lists the sign-in methods and links Google (issue 43). A refused Google sign-in comes back to the app as `/sign-in?problem=<slug>`. See Frontend in the architecture plan.

The web app lists the household's recipes and opens one (`src/web/src/features/recipe/`, issue 113), reading `GET /api/households/{id}/recipes` and `.../{recipeId}`. Amounts are mapped exactly (fractions as `BigInt` ratios) to Kitchen quantities and rendered through the TypeScript port at the chosen scale and units; the choice is kept per recipe in `localStorage`. What the person has read (household id, list, each recipe opened) is also saved in IndexedDB so it opens offline; the store holds one account's data and is cleared on sign-out, on a 401 and when another account signs in. A screen wake lock keeps the screen on while a recipe is open.

The structured recipe editor (`src/web/src/features/recipe/editor/`, issue 114) is a form over a draft model (`recipeEditor.ts`): title, ingredient groups of lines, step groups of steps. A line is free text parsed as you type by the Kitchen port into quantity, unit, food and note chips; the person can correct each chip, and editing the text again re-reads it and replaces the corrections visibly. The original text is always what is saved as the line's `text`; a line the parser cannot read is saved with no parts. A save is `POST` for a new recipe, or `PUT` carrying the `version` it started from and the id of every group, line and step it kept; a 400 `recipe-invalid` problem names a `field` that the form shows and focuses, and a 409 `recipe-changed` offers to load the latest version. Lines and steps move within and between groups, and groups move, through pure operations in the draft model (`moves.ts`); removing a group moves its lines or steps to the previous group, or the next when it is first, and the only group cannot be removed. Pointer drag is SortableJS behind `ui/AppSortable.vue` ([ADR 0018](../decisions/0018-sortablejs-for-drag.md)); Alt with the up or down arrow moves a row from its handle or any field in it, and each move is announced in one polite live region. Pasting more than one line into an ingredient line's text field is read by `pastedBlock.ts` (headings become groups) and applied by the draft model, which remembers the keys of what the last paste created so one Undo removes exactly that; the notice is a status with an Undo button, and Ctrl or Cmd with Z undoes until the member types. Editing needs a connection: nothing is queued offline, and a save refreshes the offline copy of the recipe and of the list.

## Rules

1. Dependencies point inward. The core references no data source, and a data source never references Application. `tests/KungFood.Architecture.Tests/DependencyRules.cs` enforces this.
2. Transports hold no logic: map, send through the message bus, map back. A use case that says no returns a FluentResults `Result` carrying an `Error` from `KungFood.Application`; the controller maps each one to a problem details body ([doc/problems.md](../problems.md)). Every action names a policy or `[AllowAnonymous]`: `SignedIn` for an action that needs an account and no household, `HouseholdMember` for one that acts in a household. Access checks at the HTTP edge are ASP.NET Core authorization policies, named by a constant and applied with `[Authorize(Policy = ...)]`; a policy's handler asks through the message bus and the decision stays in an interactor (hard rule 16). An action in a household route carries the `HouseholdMember` policy, whose handler resolves the `Caller` and hands it to the action. The one exception is the passkey ceremony, which stays in `AuthController` because it is bound to the request's cookies; Identity runs it there, over a store that sends everything it keeps or reads through the bus.
3. A request flows: controller, `IMessageBus`, `Handle` in `KungFood.Interactors`, a port in `KungFood.Repositories`, its adapter in `src/DataSources`.
4. Handlers reach the outside world only through ports, injected normally.
5. A slice has one `[WolverineHandler]` class, `<Slice>Handlers`, with one `Handle` per message. One slice does not call another slice's handler.
6. One library per data source type: `src/DataSources/KungFood.DataSources.<Type>`.
7. Every query and command is scoped to a household: a message carries a `Caller` (account and household) that only `ResolveCaller` can make for a member (over HTTP the `HouseholdMember` policy sends it, not the controller), and a port method takes `householdId`. A message or port method that works outside a household is listed with a reason in `tests/KungFood.Architecture.Tests/HouseholdScopeAllowList.cs`. `HouseholdScopeRules` fails on one that is neither scoped nor listed, and on a stale entry ([ADR 0007](../decisions/0007-household-scoping.md)).
9. Postgres row-level security is the second line ([ADR 0013](../decisions/0013-row-level-security.md)). The application connects as `kungfood_app`, which owns nothing and cannot bypass RLS; the migrator connects as the server's role and owns the tables. `Households`, `HouseholdMembers`, `Eaters`, the five recipe tables, `RecipeVersions` and `Imports` have forced policies on the transaction-local setting `kungfood.household_id`, which the Postgres data source sets from the `householdId` each repository method receives. Registration, `ResolveCaller`, listing an account's households and accepting an invitation use narrow, documented paths. The AppHost declares both connection strings and the role's password. `RowLevelSecurityGuard` in the integration tests fails when a household table has no forced policy.
8. Files go through `IBlobStore` (`KungFood.DataSources.S3`, [ADR 0008](../decisions/0008-s3-emulator-and-blob-keys.md)): every call takes `Guid householdId`, the adapter issues the `BlobId` and composes the object key, and another household's blob reads as absent. Contract tests in `KungFood.Testing` run against the in-memory fake (Specs) and the adapter on the floci emulator (Integration.Tests).

10. Photos are read and resized through `IImageProcessor` (`KungFood.DataSources.Imaging`, [ADR 0002](../decisions/0002-managed-image-processing.md)). It works on bytes, so it is exempt from the household rule; it refuses a file by result, never by exception; and it reads the header and checks the input, pixel and edge limits before any pixel is allocated. Nothing calls it in production yet. Its contract and the real-photo fixtures run in `KungFood.Imaging.Tests`, which needs no Docker.
11. A page's recipe is read through `IRecipePageReader` (`KungFood.DataSources.RecipePages`, [ADR 0021](../decisions/0021-recipe-page-reader.md)): the HTML text and the page's address in, an `ExtractedRecipe` or nothing out, from JSON-LD first and microdata second. It does no I/O, so it is exempt from the household rule; it never throws; and the author's wording is only cleaned of entities, tags and whitespace. `CompletenessScore` in `KungFood.Domain.Imports` says whether the result is good enough to skip the model fallback. `DraftImport` calls it on the decoded snapshot. Its saved pages run in `KungFood.RecipePages.Tests`, which needs no Docker.

12. A page is fetched through `IPageFetcher` (`KungFood.DataSources.PageFetcher`, [ADR 0020](../decisions/0020-guarded-page-fetch.md)), which owns every request guard: the address is checked on the IP the socket connects to, redirects are followed by hand and re-checked, only default ports are used, size, time, content type and robots.txt are enforced, and a failure is a typed `ImportFailure`, not an exception. The port takes a URL and no household, so it is listed in the household allow-list. `PageFetcher:AllowLoopbackForTests` exists for tests only: the AppHost never sets it, and only the integration tests' `RunningSystem` and the acceptance tests' `SystemUnderTest`, which add it to the API resource of the AppHost they build through `Aspire.Hosting.Testing`, do.
13. An import (`Imports` slice) is started by `StartImport`, which records it as queued and returns the message `FetchImport` as a cascaded message. Wolverine is configured with durable local queues over the Postgres message store (`UseDurableLocalQueues`), so the queued message is kept in the inbox and delivered again after a restart; `FetchImport` does nothing for an import that is not queued, so a second delivery is harmless. The snapshot's bytes go to `IBlobStore` under the household; the import keeps the blob id and the facts (including the charset the site named), and the API never serves either. The slice has three messages, each handled in `ImportsHandlers`, and saving its draft is a fourth step in the `Recipes` slice:
14. A model is asked through `IModelGateway` (`KungFood.DataSources.Models`, [ADR 0023](../decisions/0023-model-gateway.md)): a capability, instructions and input in, a typed answer out, checked against the schema of its type. It is exempt from the household rule. A handler does not call it directly but takes `ModelCaller` (`KungFood.Interactors/Models`), which refuses a household at its monthly cap before anything is sent, records the tokens and exact cost of each call in `ModelCalls`, and turns "unavailable", "over the cap" and "not in the schema" into refusals. The provider is `Models:Provider` (`Bedrock`, `Anthropic`, `OpenAI`, `OpenAICompatible` or none); the Bedrock client is built on first use so the API starts with no AWS credentials. Nothing calls a model yet.
    - `StartImport` records the import as queued and cascades `FetchImport`.
    - `FetchImport` fetches the page, keeps the snapshot, marks the import fetched and cascades `DraftImport`; a page that cannot be fetched fails the import with a typed `ImportFailure` and stores nothing.
    - `DraftImport` loads the snapshot's bytes, decodes them (`PageText`: byte-order mark, then the site's charset, then a meta declaration in the first kilobyte, then UTF-8), reads them with `IRecipePageReader` against the snapshot's final URL and builds an `ImportDraft` (`ImportDraft.From`, pure; each ingredient line goes through the Kitchen parser and keeps its text, and a line the parser cannot read is kept as written and flagged unsure). The draft is stored as one `jsonb` column on the `Imports` row, written like a recipe version snapshot ([ADR 0017](../decisions/0017-recipe-versions-as-snapshots.md): exact quantities as decimal strings, members added later read as absent). A page with no title, ingredient or step fails the import as `NothingReadable` and keeps its snapshot. The message does nothing for an import that is queued or failed, is safe to deliver twice, and running it again on a drafted import replaces the draft with the one the same snapshot gives.
    - `DraftImport` also runs the two optional model jobs of issue 139 ([ADR 0025](../decisions/0025-model-fallback-for-imports.md)), through `ModelCaller` (`ImportModelFallback` in the `Imports` slice), after the deterministic reading and never instead of it. When the reading lacks a title, an ingredient line or a step, `IReadableText` (`KungFood.DataSources.RecipePages`) gives the page's visible text, at most 24,000 characters, and the `ExtractRecipe` capability returns a `PageGapsAnswer`; `GapFilling` (domain, pure) takes only the lacking parts, and only quotes that are found in that text. When lines are still unsure, one `ReadIngredientLines` call returns an `IngredientLinesAnswer` that `LineSuggestions` (domain, pure) checks against each source line before the Kitchen engine reads its amount texts and unit names; a line that fails stays unsure. The draft carries `AiFilled` (title, ingredients, steps), `SuggestedByAi` on lines and `AiModels`, and `CreateRecipe` with an `importId` whose draft has any of them is refused as `ImportNeedsAiReview` unless the request says `aiReviewed`. A refusal of either job leaves the deterministic draft. A rerun calls the model again.
    - `CreateRecipe` with an `importId` (`Recipes` slice, issue 134, [ADR 0024](../decisions/0024-saving-an-import-with-provenance.md)) saves the member's reviewed content as a recipe: the import must be the household's and drafted (`NoSuchImport`, `ImportHasNoDraft`, `ImportAlreadySaved`), the recipe's `RecipeProvenance` is stamped from the import's snapshot and draft (with the model ids when a model filled anything, `AiModel`) and never from the request, and `IImportRepository.MarkSavedAsync` moves the import from drafted to saved in one conditional update, so a second save is refused.
    - `UndoImport` (`Imports` slice, issue 135, [ADR 0026](../decisions/0026-undoing-an-import.md)) undoes a saved import: `NoSuchImport` for another household's, `ImportNotSaved` for any import not in the saved state (so a second undo is refused), `ImportHasEdits` (with the edit count) when the recipe's version is above 1 and `confirmLosingEdits` is false. It removes the recipe (`IRecipeRepository.RemoveAsync`, one cascading delete), marks the import undone (`MarkUndoneAsync`: conditional update, snapshot, draft and recipe id cleared, `UndoneAt` and `UndoneBy` set) and then removes the snapshot blob, in that order; the two repositories do not share a transaction, so a crash between the steps is finished by running the undo again, and a blob that could not be removed is logged and left (ADR 0026, item 5).

The journeys a person walks are checked end to end by `tests/KungFood.Acceptance`: the AppHost starts the system, and Playwright drives Chromium against the web endpoint the AppHost exposes, with a virtual passkey. It references only the AppHost and never reads the database.

Each module has a `README.md` in its folder: purpose, references, rules, where things go, how to test. The projects and their references, as they are today, are drawn in [projects.md](projects.md).

See [ADR 0004](../decisions/0004-ports-and-adapters-layout.md) for why the projects are laid out this way.
