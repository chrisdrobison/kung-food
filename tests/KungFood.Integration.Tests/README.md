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

Use-case tests share `UseCases/UseCaseSystem` and its stand-ins (`ScriptedPages`, `ScriptedModels`, `ScriptedBlobs`, `ScriptedImages`; [tests README](../README.md#one-home-per-behaviour)). `ScriptedNotices` wraps the real SignalR notices and records what each household was told. `RecipePhotos/`, `Imports/`, `Shopping/`, `CookLog/`, `Calendar/`, `Export/`, `Archives/` and `Planning/` hold the photo, import, shopping list, cook log, calendar feed, export, archive and planning use cases (`Calendar/CalendarScenes` plans meals through the bus, and the window follows `AmbientClock`; `Export/Expected/` holds the JSON-LD files a recipe is compared with; a recipe whose ids the file names is kept through the repository port, any other through the bus; `ScriptedBlobs.ReadsOf` counts reads for the lazy archive; the clock reaches `SkipPlannedMeal` and `AddWeekToShoppingList` through `UseCaseSystem.Clock`); the photo budget timeout runs on `UseCases/TimedUseCaseSystem`, a second host with a clock whose timers a test fires by hand. Cascaded work is awaited with `ImportFlows.SettledAsync` or `Eventually.Is`, never a fixed sleep.

Recipe photos: `Recipes/RecipePhotosOverTheApi.cs` adds a photo over the real API, waits for the background job, reads a variant (type, cache headers), replaces, removes and deletes the recipe, and checks another household and a signed-out request; `HouseholdsApart/RecipePhotosKeptApart.cs` runs the photo repository against Postgres with two households. (Written with issue 169; compiled, not run when written.)

`HouseholdsApart/` proves that households are kept apart on real Postgres, as the application role (`kungfood_app`), with no row-level security ([ADR 0065](../../doc/decisions/0065-household-scoping-without-row-level-security.md)). Each repository has a `<Thing>KeptApart` class (or a `Postgres<Port>Contract` over `ContractHost`) that seeds two households with `Databases.SeedTwoHouseholds` and builds the adapters with `ApplicationHost.Build`: another household reads nothing of the first's and changes nothing. The four flows that find a row before a household is known are proved there too: accepting an invitation by token (`InvitationsKeptApart`), finding a calendar feed (`CalendarFeedsKeptApart`) and an access token (`AccessTokensKeptApart`) by secret hash, and listing an account's households (`RepositoriesKeptApart`); a wrong hash or another account finds nothing. `HouseholdFilterAlone` tests the context's query filter and write check, `HouseholdScopeGuard` needs no database and fails an entity with a `HouseholdId` and no filter, and a raw statement in the Postgres data source that touches a household table without `"HouseholdId"` (exemptions by file, each with its reason). `NoRowLevelSecurity` fails when a table has row-level security, a policy exists or a `kungfood_*` setting function is back. `ApplicationRole` checks the role the API connects as.

## Run

`HouseholdsApart/RecipeSearchKeptApart.cs` runs the search as the application role against real Postgres: a misspelling, a missing accent, another word form, title above ingredient, quotes and minus, a query of only punctuation, the limit, another household's match never returned, and a changed or deleted recipe's document. The backfill of recipes that existed before the migration is not tested: it would need a database at the earlier migration.
Docker must be running. The target installs the web packages the AppHost's `web` resource needs.

```
./build.ps1 Test-Integration
```
