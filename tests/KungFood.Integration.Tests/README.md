# KungFood.Integration.Tests

Tests that start the AppHost through `Aspire.Hosting.Testing` and use the real Postgres, the real S3 emulator, the Migrator and the API. They check the adapters and the flows that cross processes, such as signing in with a passkey or with Google over HTTP. Google is a stand-in: `StandInGoogle` in `tests/KungFood.StandIns` (shared with the acceptance tests) is an in-process OpenID Connect provider (discovery, signing keys, authorize and token endpoints, PKCE and the client secret checked) that `RunningSystem` starts and points the API at through the AppHost's `Google:Authority`; the tests never call Google. Recipe pages come from `StandInRecipeSite`, a local web server serving a page saved under `src/fixtures/recipe-pages` (copied to the output folder by the project file). The real API can fetch it because `RunningSystem` adds `PageFetcher__AllowLoopbackForTests=true` to the `api` resource of the AppHost it builds; the AppHost project itself never sets it, and only test fixtures do ([ADR 0020](../../doc/decisions/0020-guarded-page-fetch.md)). A test that needs the API to refuse a non-public address uses a link-local one, not loopback. The model is a stand-in too: `StandInModel` (over `StandInChatCompletions` in `tests/KungFood.StandIns`) answers on a loopback port, and `RunningSystem` starts the API with `Models:Provider=OpenAICompatible`, its base address and, through environment callbacks on the `api` resource (the AppHost forwards no routes), a free route for each capability. A test scripts an answer by the schema it was asked for and a phrase in the text; any other request gets "nothing found", so no real provider is ever reached ([ADR 0025](../../doc/decisions/0025-model-fallback-for-imports.md)). The acceptance tier still starts the API with `Models:Provider=None`.

## References

`AppHost`, `Interactors`, both data sources, `KungFood.Testing` and `KungFood.StandIns`. It may reference a data source; Specs may not.

## Rules

1. Start infrastructure only through the AppHost, never with raw containers ([hard rule 7](../../CLAUDE.md#hard-rules)). `RunningSystem` starts it once and shares it.
2. Each port with an adapter runs the shared contract from `KungFood.Testing` against the real adapter (`S3BlobStoreContract`).
3. Behaviour that needs no infrastructure belongs in Specs.

## Where things go

A folder per slice: `Eaters/EatersOverTheApi.cs`, `Invitations/InvitationsOverTheApi.cs`, `Blobs/S3BlobStoreContract.cs`. System-level checks are at the top: `DatabaseMigration.cs`, `SystemStartup.cs`.

Recipe photos: `Recipes/RecipePhotosOverTheApi.cs` adds a photo over the real API, waits for the background job, reads a variant (type, cache headers), replaces, removes and deletes the recipe, and checks another household and a signed-out request; `RowLevelSecurity/RecipePhotosUnderRowLevelSecurity.cs` runs the photo repository against Postgres with two households. (Written with issue 169; compiled, not run when written.)

## Run

`RowLevelSecurity/RecipeSearchUnderRowLevelSecurity.cs` runs the search as the application role against real Postgres: a misspelling, a missing accent, another word form, title above ingredient, quotes and minus, a query of only punctuation, the limit, another household's match never returned, and a changed or deleted recipe's document. The backfill of recipes that existed before the migration is not tested: it would need a database at the earlier migration.
Docker must be running. The `web` resource runs `npm`, so install the web packages first (`npm ci` in `src/web`).

```
dotnet test --project tests/KungFood.Integration.Tests
```
