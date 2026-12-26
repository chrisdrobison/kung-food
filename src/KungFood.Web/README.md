# KungFood.Web

The API host and the composition root. It serves the HTTP API, the OpenAPI document and Scalar (Development only), and in production the built web app. A controller maps a request to a message, sends it through the Wolverine bus and maps the result back.

## References

`Application`, `Interactors`, `Contracts`, `ServiceDefaults` and the data sources it wires in: Postgres, S3, SignalR, PageFetcher, Documents and the model libraries (`DependencyRules`; `Program.cs` wires the one provider library `Models:Provider` names). Not `Repositories` (`The_web_project_has_no_project_reference_to_Repositories`).

## Rules

1. HTTP endpoints are controllers: sealed, `ControllerBase`, `[ApiController]`, no minimal APIs. Every action declares its responses and names a policy or `[AllowAnonymous]` (`TransportRules`, hard rules [15](../../CLAUDE.md#hard-rules) and 16).
2. An action in a household route carries the `HouseholdMember` policy, and no controller resolves the `Caller` itself. The one action by someone who is not yet a member, accepting an invitation, carries `SignedIn` (`TransportRules`, [ADR 0007](../../doc/decisions/0007-household-scoping.md)).
3. Only `Program.cs` names a data source, and nothing here names EF Core or Npgsql (`IdentityBoundaryRules`, `TransportRules`).
4. ASP.NET Core Identity and the OpenID Connect handler stay in `Auth/` ([ADR 0006](../../doc/decisions/0006-identity-stays-in-the-transport.md), [ADR 0015](../../doc/decisions/0015-google-sign-in.md)).
   The Google routes are GET navigations, so the `X-KF-Request` rule never applies to them; the handler's state and correlation cookie are their forgery defence. Any other write route needs the header.
5. Each refusal from `KungFood.Application` becomes a problem listed in [doc/problems.md](../../doc/problems.md) (`ProblemRules`; the file is generated, `./build.ps1 Generate-Problems`).
6. The committed OpenAPI document `src/web/openapi.json` matches what this project serves (`OpenApiContract`).
7. Production starts from pre-generated Wolverine code. `Internal/Generated` is written by `./build.ps1 Generate-Code`, never committed, and compiled in only by `./build.ps1 Publish-Web` and `./build.ps1 Publish-Images` (`PregeneratedWolverine=true`); `Program.cs` sets `ApplicationAssembly` to this assembly and ends in `RunJasperFxCommands` ([ADR 0066](../../doc/decisions/0066-pre-generated-handler-code-in-production.md)). `ProductionStart` in the Integration tier proves it.
8. The root holds `Program.cs` and `AssemblyInfo.cs` only. Every other file goes in a folder named for what it holds (`WebLayoutRules`, hard rule 17).
9. Settings are read through a class with a `Section` constant, never by key. `doc/site/docs/configuration/reference.md` is generated from those classes (`ConfigurationDocument`, `./build.ps1 Generate-Config`).

## Where things go

`Controllers/` for endpoints (`EatersController.cs`, `RecipesController.cs`, `ImportsController.cs`, `GoogleController.cs`, `InvitationsController.cs`), `Auth/` for sign-in and policies (`GoogleHosting.cs` configures the Google handler), `Mapping/` for Domain to Contracts mapping (`EaterMapping.cs`, `RecipeMapping.cs`, `RecipeHistoryMapping.cs` and `ImportMapping.cs`, which also writes the sentence for each import failure), `Problems/` for the problem types and the refusals that become them, and `Hosting/` for the API and web app wiring that `Program.cs` calls. `RecipesController` also serves a recipe's history: its versions, the changes between two of them and a restore. `Program.cs` wires everything.

A folder's namespace follows its name (`KungFood.Web.Auth`, `.Controllers`, `.Mapping`, `.Hosting`); `Problems/` stays in `KungFood.Web`, because a namespace `KungFood.Web.Problems` would hide the static class `Problems`.

`Mcp/` holds the MCP server's tools (`RecipeTools`, `PlanTools`, `ShoppingTools`), their text writers (`*Reply`) and `Outputs/`, the structured content each tool returns ([ADR 0061](../../doc/decisions/0061-mcp-server-with-access-tokens.md)). A tool only sends an existing query through the bus with the caller the access token resolved to and maps the answer; it has no logic of its own, and a bad input is a tool error, not an exception. `/mcp` is authenticated by the `AccessToken` scheme in `Auth/AccessTokenAuthenticationHandler.cs` and nothing else: the `McpAccess` policy names that scheme, so the session cookie never reaches it. The scheme takes a hand-made access token or, failing that, an OAuth access token read by `OAuth/OpenIddictAccessTokens.cs` ([ADR 0080](../../doc/decisions/0080-oauth-authorization-server.md), slice B), makes the same principal and `Caller` of either, and every failure is one 401 with `WWW-Authenticate: Bearer resource_metadata="..."`, which names the document `OAuthProtectedResourceController` serves. `Hosting/McpHosting.cs` wires it. `update_shopping_list` ([ADR 0062](../../doc/decisions/0062-mcp-shopping-list-changes.md)) is the one tool that changes data: it carries `[Authorize(Policy = McpAccessPolicy.ChangeShoppingList)]`, `McpHosting` calls `AddAuthorizationFilters()` so a token without the permission is not shown it and is refused, and `Auth/McpPermissionHandler.cs` asks the bus; the decision is the domain's. A removal changes nothing without `confirm: true`. `save_recipe` ([ADR 0064](../../doc/decisions/0064-mcp-save-recipe.md)) carries `McpAccessPolicy.ChangeRecipes` the same way and sends `SaveRecipeFromAssistant` with the access token's id and name, which `Auth/HttpContextAccessTokenExtensions.cs` reads from the claims `AccessTokenAuthenticationHandler` sets. `log_cook` ([ADR 0070](../../doc/decisions/0070-mcp-log-cook.md)) carries `McpAccessPolicy.ChangeCookLog` the same way and sends the cook log's own `RecordCookLogEntry`; it only adds an entry. `propose_week_plan` and `validate_week_plan` (the plan check, sending `CheckMealPicks`) are read-only for every token; `commit_week_plan` ([ADR 0063](../../doc/decisions/0063-mcp-week-plan-tools.md)) carries `McpAccessPolicy.ChangeWeekPlan` the same way and only adds meals, sending the app's `AcceptWeekProposal`; a token's permissions are a set, mapped from the API's list of names in `Mapping/AccessTokenMapping.cs`.

`Imports/ImportFileSizeLimitAttribute.cs` is the size limit on an uploaded import file.

A refusal on the Google routes is a problem to a script and a redirect to `/sign-in?problem=<slug>` (`/account?problem=<slug>` when linking) to a browser navigation, which sends `Accept: text/html` ([ADR 0015](../../doc/decisions/0015-google-sign-in.md), decision 13).

## Setting up Google sign-in

Optional. Without it the app runs, `GET /api/auth/providers` says `google: false` and the Google routes answer `external-sign-in-not-configured`. The owner does this once, in Google Cloud:

1. Create or choose a project in the Google Cloud console, and open Google Auth Platform.
2. Configure the consent screen. User type External. App name, support email, and developer contact email are required. Scopes: only `openid`, `email` and `profile`, which need no verification review. While the app is in Testing, add each person who will sign in as a test user; publish the app to let anyone in.
3. Create an OAuth client: application type Web application.
4. Under Authorised redirect URIs add `<origin of the API>/api/auth/google/callback`. Production: `https://<your host>/api/auth/google/callback`. Development with the AppHost: `http://localhost:<port of the web resource>/api/auth/google/callback` (the Vite dev server's port, on the web resource in the Aspire dashboard; it changes between runs unless you fix it in the AppHost). No authorised JavaScript origin is needed: the browser never calls Google from our page.
5. Copy the client id and client secret.
6. Give them to the AppHost as parameters, kept out of the repository:

```
aspire secret set Parameters:google-client-id "<client id>" --apphost src/KungFood.AppHost
aspire secret set Parameters:google-client-secret "<client secret>" --apphost src/KungFood.AppHost
```

   The AppHost declares `google-client-id` and `google-client-secret` (a secret) only when the first is set, and passes them to the API as `Google__ClientId` and `Google__ClientSecret`. A production host sets those two environment variables, and forwards the scheme and host from its proxy (`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`) so the redirect URI the handler builds is the `https` one registered. `Google__Authority` is for tests and is normally left unset.

## Setting up the OAuth server

`OAuth:KeySecret` (at least 32 characters) is required; the AppHost generates and keeps it as the parameter `oauth-key-secret`. Every key of the authorization server comes from it ([ADR 0080](../../doc/decisions/0080-oauth-authorization-server.md), decision 10), so keep it: changing it ends every connection an assistant has made, and the host refuses to start if the stored signing key cannot be opened with it. The issuer and the resource are the first of `Passkeys:Origins` and its `/mcp`. `ClientMetadata:ExtraHosts` adds hosts a `client_id` may name beside `claude.ai` and `chatgpt.com`. `OAuth/` holds the wiring; the endpoints are `OAuth*Controller` and are not in the OpenAPI document except the consent API.

## Setting up data protection

`DataProtection:KeySecret` (at least 32 characters) is required and is a secret of its own, not `OAuth:KeySecret`; the AppHost generates and keeps it as the parameter `data-protection-key-secret`, and Production sets it as a secret. It seals the keys of ASP.NET Core data protection that `DataProtection/` keeps in the database ([ADR 0109](../../doc/decisions/0109-data-protection-keys-in-postgres.md)), and the households' model keys are sealed under a key derived from it ([ADR 0198](../../doc/decisions/0198-household-model-keys-sealed-in-the-data-source.md)): changing it signs everyone out and makes each household save its model key again. Keys are shared by the fixed application name `kung-food`.

## Live notices

`/api/households/{householdId}/live` is a SignalR hub, mapped in `Program.cs` with the `HouseholdMember` policy (`KungFood.DataSources.SignalR`, [ADR 0049](../../doc/decisions/0049-live-shopping-list.md)). It is not in OpenAPI. WebSockets only, no negotiate step, and the session cookie authenticates the upgrade: a signed-out caller gets 401 and a non-member 404. A client receives the method `changed` with `{"entity": "shopping-list", "version": <number>}` and reads the list again when the version is higher than the one it holds.

## Recipe photos

`Controllers/RecipePhotosController.cs` has `PUT`, `DELETE` and `GET .../photo/{variant}` ([ADR 0033](../../doc/decisions/0033-recipe-photos.md)). The upload checks the 15 MB limit before buffering (`RecipePhotos/RecipePhotoSizeLimitAttribute.cs`, 413 `recipe-photo-too-large`); the image action sets `Cache-Control: private, max-age=31536000, immutable` and `X-Content-Type-Options: nosniff` and returns a file, so it declares `[ProducesResponseType(typeof(byte[]), ...)]` and not `ActionResult<T>`. `Mapping/RecipePhotoMapping.cs` shapes the `photo` of a recipe and a list item, with the failure sentences.

## Public pages

`PublicPages/` holds Razor components (`CookbookPage`, `RecipePage`, `NotFoundPage`) that `PublicPageRenderer` renders to static HTML with `HtmlRenderer`: no script, no `blazor.js`, every value encoded by the framework. The only raw markup is the one stylesheet (`PublicPageStyles`, with the hash its content security policy allows) and the recipe's JSON-LD from the writer. `PublicPageViews` turns what the use case read into what a page shows, and `PublicPageHeaders` sets the headers every public response sends. `Controllers/PublicCookbookPagesController.cs` serves `GET` and `HEAD` `/c/{token}`, `/c/{token}/{recipeId}` and `/c/{token}/{recipeId}/photo/{variant}` anonymously and outside the OpenAPI document; every refusal, and any other address under `/c/`, is the same 404 page. `/c/` is left out of the single-page app's fallback (`WebAppHosting`), the service worker's and the Vite dev proxy. Absolute addresses come from `Hosting/PublicOrigin.cs`, the first of `Passkeys:Origins`, never the request's Host ([ADR 0097](../../doc/decisions/0097-a-public-page-for-a-cookbook.md)). The owner's side is `PublicCookbookLinksController`.

The pages have the app's look ([ADR 0189](../../doc/decisions/0189-the-public-page-in-the-apps-look.md)):

- The policy allows the stylesheet by its hash, so a `style` attribute is blocked: give a colour or a shape a class.
- The stylesheet's variables are `theme.css`'s, by the same names and values; a test fails when one differs.
- `/c/fonts/{name}` serves the files in `PublicPages/Fonts/`, embedded in the assembly, for a year, at an address that carries the file's hash.
- A recipe with no photo has the web app's drawn cover: `PublicCoverChoice` ports `chooseCover`, and `web/src/features/recipe/cover/recipeCovers.json` is embedded. Change the rule in both, with a row in `src/fixtures/recipe-covers.json`.

## Tests

```
./build.ps1 Test-Web
./build.ps1 Test-Architecture
```

`Mapping/RecipeMapping.cs` carries a recipe's yield, times and notes both ways and `Mapping/RecipeHistoryMapping.cs` the history kinds for them; a bad value is a problem naming the field ([ADR 0035](../../doc/decisions/0035-yield-times-and-notes.md)).

`RecipesController` has `GET .../recipes/tags` (`ListRecipeTags`) and a repeatable `tag` on the list; tag refusals are `recipe-tag-invalid` (with `field` and `reason`) and `recipe-tag-filter-too-many`.

`CookbooksController` (with `Mapping/CookbookMapping.cs`) serves cookbooks under `/api/households/{householdId}`: list, create (201 and a location), get, update, delete, `PUT` and `DELETE .../cookbooks/{id}/recipes/{recipeId}`, `PUT .../cookbooks/{id}/order` and `GET .../recipes/{recipeId}/cookbooks`. Refusals are `no-such-cookbook`, `cookbook-name-invalid` (with `reason`), `cookbook-name-taken`, `cookbook-description-too-long`, `cookbook-order-mismatch` and `cookbook-full` ([ADR 0041](../../doc/decisions/0041-cookbooks.md)).

`CookLogController` (with `Mapping/CookLogMapping.cs`) serves the cook log under `/api/households/{householdId}/recipes/{recipeId}/cook-log`: list, record (201 and a location), change and delete ([ADR 0045](../../doc/decisions/0045-cook-log.md)). `CookLogController` also maps the planned-meal refusals. The recipe mapping carries the summary on `RecipeDetail.cookLog` and `RecipeListItem.lastCookedOn`.

`ShoppingListController` (with `Mapping/ShoppingMapping.cs`) serves the shopping list under `/api/households/{householdId}/shopping-list` ([ADR 0048](../../doc/decisions/0048-shopping-list.md)): get, put or remove a recipe's share (`recipes/{recipeId}`), add an item by hand (`items`, with an optional client `id` that makes sending it twice add it once), check (`items/{itemId}/checked`), delete an item and clear checked (`checked`). Every change answers 200 with the whole list; problems `no-such-shopping-item`, `recipe-not-on-shopping-list`, `shopping-scale-invalid`, `shopping-text-invalid`, `shopping-item-id-invalid`.

`WeekPlansController` (with `Mapping/WeekPlanMapping.cs`) serves week plans under `/api/households/{householdId}` ([ADR 0051](../../doc/decisions/0051-week-plan-by-hand.md)): get a week (`week-plans/{monday}`), add (`.../meals`), change (`.../meals/{mealId}`), place (`.../meals/{mealId}/place`) and remove a meal, the next planned day of a recipe (`recipes/{recipeId}/planned?from=yyyy-MM-dd`), skipping a meal (`PUT week-plans/{monday}/meals/{mealId}/skipped`, `{skipped, today}`, [ADR 0054](../../doc/decisions/0054-how-did-it-go.md)) and adding a week to the shopping list (`POST week-plans/{monday}/shopping-list`, [ADR 0052](../../doc/decisions/0052-shopping-list-from-a-week.md), answering `{recipesAdded, replacedRecipeIds, shoppingListVersion, week}`). Every change answers 200 with the whole week; problems `no-recipe-meals-to-shop`, `week-invalid`, `planned-place-invalid`, `planned-meal-kind-invalid`, `planned-meal-scale-invalid`, `planned-meal-note-too-long`, `planned-meal-eaters-invalid`, `plan-day-full`, `no-such-planned-meal`, and for leftovers ([ADR 0053](../../doc/decisions/0053-leftovers-in-the-week-plan.md)) `leftovers-source-invalid` and `leftovers-before-source`, and for "How did it go?" ([ADR 0054](../../doc/decisions/0054-how-did-it-go.md)) `planned-meal-not-a-recipe-meal`, `planned-meal-other-recipe`, `planned-meal-already-recorded` and `planned-meal-in-the-future`. Suggested meals ([ADR 0055](../../doc/decisions/0055-suggest-meals-by-code.md)): `POST week-plans/{monday}/proposal` (`{days, today, without?}`, answering `{days: [{day, pick, alternates}]}`, changes nothing) and `POST week-plans/{monday}/proposal/accepted` (`{picks: [{day, recipeId}]}`, answering the week); problems `proposal-days-invalid`, `proposal-without-too-long` and `proposal-picks-invalid`. Every meal reads with `outcome`; recording a cook takes an optional `plannedMeal` of `{week, mealId}` on `POST .../cook-log`.

`EatersController` also serves `PUT .../eaters/{eaterId}/foods` (the foods an eater does not eat, problem `eater-foods-invalid`) and `FoodsController` `GET .../foods?q=` (catalogue search, at most 20) ([ADR 0057](../../doc/decisions/0057-foods-an-eater-does-not-eat.md)).

The week read and every answer that carries a week give each `PlannedMealDetail` `foodConflicts` (the recipe's `RecipeFoodConflictDetail` type, for the meal's own eaters) ([ADR 0059](../../doc/decisions/0059-food-warnings-on-the-week-plan.md)).

`ExportController` serves `GET .../recipes/{recipeId}/export` (`application/ld+json`, an attachment named from the title) and `GET .../export` (`application/zip`, `kung-food-<date>.zip`), both under the household member policy with `no-store` and `nosniff`; refusals are `no-such-recipe` and `no-such-household`. The controller passes `ExportHousehold` a writer, `Export/ZipArchiveResponseWriter`, which the handler calls while its repositories are alive; it streams the lazy entries into a `ZipArchive` over the response body with asynchronous calls only (Kestrel refuses synchronous writes) and holds no logic of what is exported.

`ArchiveRestoresController` (with `Mapping/ArchiveRestoreMapping.cs`, `Archives/ArchiveSizeLimitAttribute.cs` and `Archives/ArchiveSentences.cs`) serves `POST /api/households/{householdId}/archive-restores` (multipart `file`, `202` with the queued restore and a `Location`), `GET .../archive-restores/{restoreId}` and `GET .../archive-restores` (the latest ten, newest first). The size filter refuses a declared body over 100 MiB plus framing before it is read; the file is read with asynchronous calls only. Refusals are `archive-invalid` (400, the detail saying which guard), `archive-too-large` (413) and `no-such-archive-restore` (404) ([ADR 0043](../../doc/decisions/0043-bringing-an-archive-back-in.md)).
