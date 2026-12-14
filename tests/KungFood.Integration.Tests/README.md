# KungFood.Integration.Tests

Tests that start the AppHost through `Aspire.Hosting.Testing` and use the real Postgres, the real S3 emulator, the Migrator and the API. They check the adapters and the flows that cross processes, such as signing in with a passkey or with Google over HTTP. Google is a stand-in: `StandInGoogle` in `tests/KungFood.StandIns` (shared with the acceptance tests) is an in-process OpenID Connect provider (discovery, signing keys, authorize and token endpoints, PKCE and the client secret checked) that `RunningSystem` starts and points the API at through the AppHost's `Google:Authority`; the tests never call Google. Recipe pages come from `StandInRecipeSite`, a local web server serving a page saved under `src/fixtures/recipe-pages` (copied to the output folder by the project file). The real API can fetch it because `RunningSystem` adds `PageFetcher__AllowLoopbackForTests=true` to the `api` resource of the AppHost it builds; the AppHost project itself never sets it, and only test fixtures do ([ADR 0020](../../doc/decisions/0020-guarded-page-fetch.md)). A test that needs the API to refuse a non-public address uses a link-local one, not loopback. The model is a stand-in too: `StandInModel` (over `StandInChatCompletions` in `tests/KungFood.StandIns`) answers on a loopback port, and `RunningSystem` starts the API with `Models:Provider=OpenAICompatible`, its base address and, through environment callbacks on the `api` resource (the AppHost forwards no routes), a free route for each capability. A test scripts an answer by the schema it was asked for and a phrase in the text; any other request gets "nothing found", so no real provider is ever reached ([ADR 0025](../../doc/decisions/0025-model-fallback-for-imports.md)). The acceptance tier still starts the API with `Models:Provider=None`.

## References

`AppHost`, `Interactors`, both data sources, `KungFood.Testing` and `KungFood.StandIns`. It may reference a data source; Specs may not.

## Rules

1. Start infrastructure only through the AppHost, never with raw containers ([hard rule 7](../../CLAUDE.md#hard-rules)). `RunningSystem` starts it once and shares it.
2. Each port with an adapter runs the shared contract from `KungFood.Testing` against the real adapter (`S3BlobStoreContract`), until its slice's use cases are tested here; then the contract and the fake go ([tests README](../README.md#one-home-per-behaviour)).
3. A pure rule belongs in Specs.

## Where things go

A folder per slice: `Eaters/EatersOverTheApi.cs`, `Invitations/InvitationsOverTheApi.cs`, `Blobs/S3BlobStoreContract.cs`. System-level checks are at the top: `DatabaseMigration.cs`, `SystemStartup.cs`.

`UseCases/UseCaseSystem.cs` is the application without HTTP, one for the run: `AddKungFoodPostgres`, `AddKungFoodS3` and `AddKungFoodInteractors` wired as `Program.cs` wires them, connected as the application's role, with its messages in a schema of its own (`usecases`) and `AmbientClock`, a clock each test sets for itself. `Cookbooks/` is the first slice tested through it; `CookbookAdapterGuards.cs` there holds what only the adapter can show.

Use-case tests share `UseCases/UseCaseSystem` and its stand-ins (`ScriptedPages`, `ScriptedModels`, `ScriptedBlobs`, `ScriptedImages`; [tests README](../README.md#one-home-per-behaviour)). `ScriptedNotices` wraps the real SignalR notices and records what each household was told. `RecipePhotos/`, `Imports/`, `Shopping/` and `CookLog/` hold the photo, import, shopping list and cook log use cases; the photo budget timeout runs on `UseCases/TimedUseCaseSystem`, a second host with a clock whose timers a test fires by hand. Cascaded work is awaited with `ImportFlows.SettledAsync` or `Eventually.Is`, never a fixed sleep.

Recipe photos: `Recipes/RecipePhotosOverTheApi.cs` adds a photo over the real API, waits for the background job, reads a variant (type, cache headers), replaces, removes and deletes the recipe, and checks another household and a signed-out request; `RowLevelSecurity/RecipePhotosUnderRowLevelSecurity.cs` runs the photo repository against Postgres with two households. (Written with issue 169; compiled, not run when written.)

`HouseholdScoping/` proves the context's query filter and write check without row-level security. `HouseholdScopeGuard` needs no database: it fails an entity with a `HouseholdId` and no filter, and a raw statement in the Postgres data source that touches a household table without `"HouseholdId"` (exemptions by file, each with its reason). `HouseholdFilterAlone` reads and writes through the database owner's connection. Each `*WithoutRowLevelSecurity` class runs the tests of a `*UnderRowLevelSecurity` class (or a contract or adapter-guard class) again through `[InheritsTests]` with `[WithoutRowLevelSecurity]`, which makes `ApplicationHost.Build` connect as the owner, so a repository that forgot its household shows another household's rows. A new repository test class that builds its host with `ApplicationHost.Build` gets a derived class there.

## Run

`RowLevelSecurity/RecipeSearchUnderRowLevelSecurity.cs` runs the search as the application role against real Postgres: a misspelling, a missing accent, another word form, title above ingredient, quotes and minus, a query of only punctuation, the limit, another household's match never returned, and a changed or deleted recipe's document. The backfill of recipes that existed before the migration is not tested: it would need a database at the earlier migration.
Docker must be running. The target installs the web packages the AppHost's `web` resource needs.

```
./build.ps1 Test-Integration
```
