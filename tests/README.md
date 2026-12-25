# Tests

Test behaviour, not code ([hard rule 2](../CLAUDE.md#hard-rules)). The tiers, fastest first. All run with TUnit. Each tier is a target of the Cake build (`./build.ps1 Test-Specs`, `./build.ps1 --description` lists them; [ADR 0056](../doc/decisions/0056-one-cake-build.md)), and CI runs the same targets.

| Tier | Project | Needs Docker | What it proves |
|---|---|---|---|
| Architecture | [`KungFood.Architecture.Tests`](KungFood.Architecture.Tests/README.md) | no | The dependency and layout rules hold |
| Kitchen | [`KungFood.Kitchen.Tests`](KungFood.Kitchen.Tests/README.md) | no | Quantity maths, golden tables, properties |
| Food weights | [`KungFood.FoodWeights.Tests`](KungFood.FoodWeights.Tests/README.md) | no | The USDA weights script on an invented USDA-shaped folder |
| Specs | [`KungFood.Specs`](KungFood.Specs/README.md) | no | Pure rules of the domain, calling it directly: no host, no fakes |
| Imaging | [`KungFood.Imaging.Tests`](KungFood.Imaging.Tests/README.md) | no | The image processor on real photos and hostile files: upright variants, colour, limits |
| Models | [`KungFood.Models.Tests`](KungFood.Models.Tests/README.md) | no | The model gateway and the provider libraries against a stand-in chat client and a local chat-completions server (`KungFood.StandIns`): typed and non-conforming answers, unavailable, usage and price, the two answers an import asks for, no model call |
| Page fetcher | [`KungFood.PageFetcher.Tests`](KungFood.PageFetcher.Tests/README.md) | no | The page fetcher's guards: address classification, redirects, size, time and content type, against a local server |
| yt-dlp | [`KungFood.YtDlp.Tests`](KungFood.YtDlp.Tests/README.md) | no | The YouTube video reader against a shell script standing in for yt-dlp: arguments, captions choice, failures, time limit, environment |
| Recipe pages | [`KungFood.RecipePages.Tests`](KungFood.RecipePages.Tests/README.md) | no | The recipe page reader on saved pages: JSON-LD in its awkward shapes, microdata, pages with no recipe, hostile text |
| Documents | [`KungFood.Documents.Tests`](KungFood.Documents.Tests/README.md) | no | The PDF, Word and Paprika readers on files the tests build: lines in order, tables, no text layer, damaged, password, page, text and zip-bomb limits; Paprika entries, bad entries, photos, recipe and expansion limits |
| Web host | [`KungFood.Web.Tests`](KungFood.Web.Tests/README.md) | no | The API host in process: routes, protection, OpenAPI |
| Integration | [`KungFood.Integration.Tests`](KungFood.Integration.Tests/README.md) | yes | Use cases, adapters and flows against the AppHost's real Postgres and blob store |
| Acceptance | [`KungFood.Acceptance`](KungFood.Acceptance/README.md) | yes, and Chromium | A person's journey in a real browser against the whole system the AppHost starts |

[`KungFood.Testing`](KungFood.Testing/README.md) is a library, not a tier: port contracts and fixtures shared by Specs, Imaging and Integration. `KungFood.StandIns` is the other library: stand-ins for outside services (an OpenID Connect provider playing Google, the part of Drive's API the importer reads, and a small web site serving the pages a test gives it, which the API fetches over loopback) and `MailpitInbox`, which reads the mail the real Mailpit of the AppHost caught, by recipient address, shared by Integration and Acceptance. It references nothing of ours. [`KungFood.Imaging.Measurement`](KungFood.Imaging.Measurement/README.md) is a console harness for time and memory, not a test project. Photos for the image tests are in [`fixtures/images`](fixtures/images/SOURCES.md).

The web app has its own tier: Vitest for stores, the Kitchen port, pages and `ui/` components, run by the `Web-Checks` target ([web README](../src/web/README.md)). It writes a JUnit report that CI uploads. The commands for every tier are in [CLAUDE.md](../CLAUDE.md#commands).

## One home per behaviour

A behaviour is tested once, in the tier where the test is worth most. No repository fake remains: every slice's use cases run on real Postgres.

| Behaviour | Its one home | Fakes |
|---|---|---|
| A pure rule (a function in `KungFood.Domain` or `KungFood.Kitchen`, no IO) | `KungFood.Specs/Rules/<Slice>/`, calling the domain directly (Kitchen: `KungFood.Kitchen.Tests`) | none |
| A use case (a command or query through the bus over stored data) | `KungFood.Integration.Tests/<Slice>/`, the real handlers on real Postgres | none for our repositories |
| The HTTP edge (route, access policy, binding, status and problem per refusal, wire shape) | `KungFood.Web.Tests`, one test per endpoint and mapping, over `EdgeOnlySite` | the bus answers what the test says |
| A journey | Acceptance | none |

A use case test shares `UseCaseSystem` (the API's handlers, bus and Postgres adapters, without HTTP), makes its own household and sets its own time in whole seconds:

```csharp
[ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
public required UseCaseSystem App { get; init; }

[Test]
public async Task Two_households_may_each_have_a_cookbook_of_the_same_name()
{
    var (sam, alex) = await App.CreateTwoHouseholdsAsync();

    var first = await App.Send<Result<Cookbook>>(new CreateCookbook(sam, "Weeknights", null));
    var second = await App.Send<Result<Cookbook>>(new CreateCookbook(alex, "weeknights", null));

    await Assert.That(first.IsSuccess).IsTrue();
    await Assert.That(second.IsSuccess).IsTrue();
}
```

A thing a test cannot run for real is a stand-in on `App`, set by the test for the data its own messages carry (a unique address, phrase or picture), because per-test ambient state, the clock included, does not reach handlers that run cascaded on a queue:

```csharp
var url = App.Pages.CreateUrl("pancakes");
App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
App.Models.Answer(ModelAsk.Mentioning("Pancakes"), answer, usage);   // no model is called
```

`App.Pages` (page fetcher), `App.Models` (model gateway; unavailable unless scripted), `App.Blobs` (counts, failed stores, refused removals around the real blob store) and `App.Images` (refusals and timings per picture around the real processor) are the stand-ins. The page reader, document readers, image processor and model budget are real.

Assert on results and later queries, never on tables. What only an adapter can show behind the handlers' own checks (an index in a race, a lock) stays an adapter test beside them. A fake remains only for what a test cannot run for real: a model, the page fetcher, the clock.

Households are kept apart by the context's query filter and write check, with no row-level security (ADR 0065). The Integration tier runs each repository against real Postgres with two households, once (`Integration.Tests/HouseholdsApart/`, `<Thing>KeptApart`), and `HouseholdScopeGuard` there fails a household entity with no filter or a raw statement with no `"HouseholdId"`.

## Rules

1. A project under `tests/` may reference only what the architecture tests allow: Specs reference no data source, EF Core, Npgsql or Aspire, and Testing references only ports and the domain (`DependencyRules`). A port whose adapter needs no infrastructure has its contract run in its own project, as Imaging does, so no Docker is needed. Acceptance references only the AppHost and the stand-ins, which reference nothing of ours, and never touches the database (`AcceptanceRules`).
2. An empty test project fails its tier, so a project is added by the slice that adds its first test.

Recipes are migrated: rules in `KungFood.Specs/Rules/Recipes/`, use cases in `KungFood.Integration.Tests/Recipes/`, the endpoints in `KungFood.Web.Tests/RecipesOverTheApi.cs`. Recipe photos and Imports are migrated the same way: rules in `Specs/Rules/RecipePhotos/` and `Specs/Rules/Imports/`, use cases in `Integration.Tests/RecipePhotos/` and `Integration.Tests/Imports/`, the endpoints in `Web.Tests/RecipePhotosOverTheApi.cs` and `Imports*OverTheApi.cs`. The in-memory recipe and import repositories and `Specs/Imports/ImportsSystem` are gone; `MessagingThroughWolverine` runs its photo restart on the real photo repository and blob store. Shopping and Cook log are migrated too: rules in `Specs/Rules/Shopping/` and `Specs/Rules/CookLog/`, use cases in `Integration.Tests/Shopping/` and `Integration.Tests/CookLog/`, the endpoints in `Web.Tests/ShoppingOverTheApi.cs` and `CookLogOverTheApi.cs`; their in-memory repositories and `InMemoryHouseholdNotices` are gone. Calendar is migrated the same way: the feed text, secret and window rules in `Specs/Rules/Calendar/`, turning the feed on and off, replacing its address and reading it in `Integration.Tests/Calendar/` (the stored hash and the lookup by hash are proved in `HouseholdsApart/CalendarFeedsKeptApart`), the endpoints in `Web.Tests/CalendarFeedOverTheApi.cs`; `Testing/InMemoryCalendarFeedRepository` is gone.

Public pages of a cookbook ([ADR 0097](../doc/decisions/0097-a-public-page-for-a-cookbook.md)) are tested as above: the token, address and preview rules in `KungFood.Specs/Rules/PublicCookbooks/`, use cases in `KungFood.Integration.Tests/PublicCookbooks/` (the lookup by token in `HouseholdsApart/PublicCookbookLinksKeptApart`), the endpoints, headers and HTML in `KungFood.Web.Tests/PublicCookbookLinksOverTheApi.cs` and `PublicCookbookPagesOverTheApi.cs`, the drawn cover of a title in `src/fixtures/recipe-covers.json` (Web.Tests and Vitest both read it), the split of an ingredient line after its amount in `KungFood.Kitchen.Tests/IngredientAmountSplitTests.cs`, the journey in `PublishingACookbook.feature`.

The print page of a cookbook ([ADR 0151](../doc/decisions/0151-printing-a-cookbook.md)): the use case in `KungFood.Integration.Tests/Cookbooks/PrintingACookbook.cs`, the HTML, headers and refusals in `KungFood.Web.Tests/PrintedCookbookOverTheApi.cs`, the menu item in `src/web/src/pages/Cookbooks.test.ts`.

The print page of one recipe ([ADR 0168](../doc/decisions/0168-printing-a-recipe.md)): what each ingredient line shows in `KungFood.Specs/Rules/Recipes/ShowingAmountsAsTheRecipePageDoes.cs`, the use case in `KungFood.Integration.Tests/Recipes/PrintingARecipe.cs`, the HTML, headers and refusals in `KungFood.Web.Tests/PrintedRecipeOverTheApi.cs`, the menu item in `src/web/src/pages/RecipePageHeader.test.ts`.

Nutrition per serving ([ADR 0153](../doc/decisions/0153-nutrition-per-serving.md)): the sums and the label rounding in `KungFood.Kitchen.Tests/NutritionTests.cs` (rows in `src/fixtures/kitchen/nutrition/`), the script in `KungFood.FoodWeights.Tests`, which lines count and what the recipe divides by in `KungFood.Specs/Rules/Recipes/NutritionOfARecipe.cs`, the seed's nutrients in `Specs/Rules/Foods/TheFoodNutrients.cs`, the stored nutrients in `Integration.Tests/Foods/FoodCatalogueInPostgres.cs`, the `nutrition` field in `Web.Tests/RecipesOverTheApi.cs`, the section in `src/web/src/features/recipe/RecipeNutrition.test.ts`.

Comments on a shared recipe ([ADR 0098](../doc/decisions/0098-comments-on-a-shared-recipe.md)) are tested the same way: the text rule and who may delete in `KungFood.Specs/Rules/RecipeComments/`, use cases in `KungFood.Integration.Tests/RecipeComments/` (the adapter's household scoping in `HouseholdsApart/RecipeCommentsKeptApart`), the endpoints in `KungFood.Web.Tests/RecipeCommentsOverTheApi.cs`, the journey in `CommentingOnASharedRecipe.feature`.

The activity of a shared cookbook ([ADR 0099](../doc/decisions/0099-activity-of-a-shared-cookbook.md)) is tested once in each place: its order, the joining of saves, the limit of 50 and what is new are pure rules in `KungFood.Specs/Rules/CookbookActivity/`; who sees what, the counts and the marks are use cases in `KungFood.Integration.Tests/CookbookActivity/` (the adapter's household scoping in `HouseholdsApart/CookbookActivityKeptApart`); the endpoints are in `KungFood.Web.Tests/CookbookActivityOverTheApi.cs`; the journey is `SeeingWhatHappenedInASharedCookbook.feature`.

Recipe search is proved in the Integration tier against real Postgres (a misspelling, "tomatoes" finding "tomato", ranking, quotes and minus, the stored document being rewritten), and the Vitest tier covers the offline substring search in the web app ([ADR 0037](../doc/decisions/0037-recipe-search.md)).

Containment, the GIN index and the household scoping of tags are proved in Integration (`HouseholdsApart/RecipeTagsKeptApart`, and a search narrowed by a tag in `Recipes/RecipesOverTheApi`), and the tags journey in Acceptance (`TaggingRecipes.feature`).

Cookbooks ([ADR 0041](../doc/decisions/0041-cookbooks.md)) are tested as [One home per behaviour](#one-home-per-behaviour) says: rules in `KungFood.Specs/Rules/Cookbooks/`, use cases in `KungFood.Integration.Tests/Cookbooks/`, the endpoints in `KungFood.Web.Tests/CookbooksOverTheApi.cs`, the journey in `CollectingRecipesInCookbooks.feature`. The cookbooks of Export and Archives are tested on Postgres (`Recipes/ExportOverTheApi.cs`, `Recipes/ArchiveRestoresOverTheApi.cs`).

Cook log (issue 194, [ADR 0045](../doc/decisions/0045-cook-log.md)): `KungFood.Specs/Rules/CookLog/` holds the date, scale, note and summary rules and `KungFood.Integration.Tests/CookLog/` records, reads, changes and separates households on real Postgres; the household scoping and the cascade are proved in Integration (`HouseholdsApart/CookLogKeptApart`, `CookLog/`), and the journey in Acceptance (`KeepingACookLog.feature`). Planning is migrated (issue 264): its rules (week plan, leftovers, skipping, the week read, food warnings, the proposer and its scoring, the shopping shares, proposal picks) are in `KungFood.Specs/Rules/Planning/`; its use cases, on real Postgres, in `KungFood.Integration.Tests/Planning/`; its endpoints, one test per endpoint and mapping with the bus stubbed, in `KungFood.Web.Tests/WeekPlansOverTheApi.cs`. Suggesting meals ([ADR 0055](../doc/decisions/0055-suggest-meals-by-code.md)) also has `SuggestingMeals.feature`, and answering a planned meal ([ADR 0054](../doc/decisions/0054-how-did-it-go.md)) `AnsweringAPlannedMeal.feature`. The older real-API journeys in `KungFood.Integration.Tests/Recipes/` were cut to what no other tier proves (issue 273): the planning, cook log and answering-a-meal ones are gone, as are most recipe, import, photo, archive and export ones.

Foods an eater does not eat (issue 219, [ADR 0057](../doc/decisions/0057-foods-an-eater-does-not-eat.md)): Specs cover the list, the catalogue search, the recipe conflicts and the proposer; Web.Tests the API shapes; Integration the row-level security of `EaterFoodExclusions` and the round trip; Acceptance one journey (`FoodsSomeoneDoesNotEat.feature`).

Food warnings on the week plan (issue 223, [ADR 0059](../doc/decisions/0059-food-warnings-on-the-week-plan.md)): Specs (`Rules/Planning/WarningOfFoodsOnThePlan.cs`) cover each meal's own eaters, leftovers, eating out and a gone recipe, and Integration (`Planning/WarningOfFoodsOnTheWeekPlan.cs`) a removed eater, another household and every week-answering command; Web.Tests the week's JSON with and without a warning; Integration the week read on Postgres and `ListIngredientLinesByRecipeIdsAsync` (only the asked recipes, never another household's); Acceptance one journey (`WarningOfFoodsOnThePlan.feature`).

Live shopping list (issue 202, [ADR 0049](../doc/decisions/0049-live-shopping-list.md)): `KungFood.Integration.Tests/Shopping/TellingTheHouseholdTheShoppingListChanged.cs` checks one notice with the new version per kept change, none for a refusal and none for another household, through `UseCaseSystem.Notices`. `KungFood.Web.Tests/LiveShoppingListOverTheApi.cs` connects a real SignalR client to the host over `EdgeOnlySite`, signed in by a test authentication scheme (the `X-Test-Account` header; the household member policy, its handler and the route are the real ones) and a real `ILiveNotices` told by the test. Integration has one test with two signed-in members and the session cookie, and Acceptance one journey with two devices of one account (`FollowingTheShoppingListLive.feature`).

Shopping list (issue 200, [ADR 0048](../doc/decisions/0048-shopping-list.md)): The shopping rules are in `KungFood.Specs/Rules/Shopping/`, the use cases in `KungFood.Integration.Tests/Shopping/`, Kitchen.Tests the summing rule from `src/fixtures/kitchen/shopping/`, Web.Tests one test per endpoint and mapping (the MCP shopping tools too, over `EdgeOnlySite`), Integration.Tests row-level security and a round trip, and `ShoppingForARecipe.feature` one journey.

Export (issue 188, [ADR 0042](../doc/decisions/0042-export.md)): the JSON-LD of two invented recipes against the files in `KungFood.Integration.Tests/Export/Expected/`, the file names, the archive's entries, manifest, versions, photos, collisions and the lazy reading are use cases on Postgres and the real blob store (`Integration.Tests/Export/`; the mappers are internal, so no pure-rule test can reach them). `KungFood.Web.Tests/ExportOverTheApi.cs` is on `EdgeOnlySite`: headers, status, each problem, a signed-out and a non-member request, and the zip written to a body that refuses synchronous IO (`AsyncOnlyStream`). Over real HTTP, `Integration.Tests/Recipes/ExportOverTheApi.cs` keeps what the bus tests do not reach: cookbooks in the download, the JPEG photo's extension and the order within each cookbook.

Bringing an archive back in (issue 190, [ADR 0043](../doc/decisions/0043-bringing-an-archive-back-in.md)): `Integration.Tests/Archives/` brings a household's export into a second household on Postgres and compares each recipe's JSON-LD apart from ids and dates (`ComparableRecipeFile`), and checks twice-adds-nothing, same title with other content, photos through the real pipeline, unreadable files, every guard and refusal (`RefusingAnArchive`), the upload kept and removed, and one household never reading another's restore. `Specs/Rules/Archives/` holds the one public pure rule, the cleaned upload name. `KungFood.Web.Tests/ArchiveRestoresOverTheApi.cs` is on `EdgeOnlySite`: 202, the wire JSON of each state, the problem and sentence of each refusal, 413 (declared size and `ArchiveSizeLimitAttribute`), uploads read with asynchronous reads only (`AsyncOnlyReadStream`), 401 and non-member 404. Integration also holds the cookbooks an archive makes or fills, over the API (`Recipes/ArchiveRestoresOverTheApi.cs`) and `HouseholdsApart/ArchiveRestoresKeptApart`; Acceptance has two more scenarios in `TakingRecipesOut.feature`. The restore runs in the background, so a test waits with `Eventually` on the restore it started.

The sample data ([ADR 0170](../doc/decisions/0170-sample-data-goes-through-the-api.md)) has one class, `KungFood.Integration.Tests/SampleData/FillingAHouseholdWithSampleData.cs`: one test starts the `sample-data` resource twice, the other runs its `generate-recipes` command with two sizes. They are what exercises the data files.

Integration also covers the food catalogue (`FoodCatalogueInPostgres`): the seed loaded once, read-only for the app role, search by another name of a food, and the rebuild after a seed change. Acceptance has one journey for it in `SearchingRecipes.feature`.

Accounts, Households, Invitations, Eaters and Access tokens are migrated the same way: rules in `Specs/Rules/{Accounts,Households,Invitations,Eaters,AccessTokens}/` (an email, a token's secret, name and permissions, an invitation's token and lifetime, an eater's name, flags and foods, a caller), use cases in `Integration.Tests/{Accounts,Households,Invitations,Eaters,AccessTokens}/` (`Households/RegisteredAccount` registers an account through the bus; `Accounts/SamplePasskey` makes a passkey with a credential id of its own), and the access token endpoints in `Web.Tests/AccessTokensOverTheApi.cs` on `EdgeOnlySite`. The endpoints of households, invitations and eaters are tested one mapping each on `EdgeOnlySite` in `Web.Tests/{Households,Invitations,Eaters}OverTheApi.cs`; the real-API tests left in `Integration.Tests/{Households,Invitations,Eaters}/*OverTheApi.cs` are a journey per slice and what only the real system proves (sessions, stored hashes, races, database-wide counts). The account endpoints are tested over the real API in Integration (`*OverTheApi.cs`). Foods and Models are migrated too (issue 275): the seed, the matcher and the food search are in `Specs/Rules/Foods/`, the price and the budget in `Specs/Rules/Models/`, asking a model in `Integration.Tests/Models/`. `Specs` holds pure rules only and has no `SpecSystem`.

Pantry (issue 327, [ADR 0079](../doc/decisions/0079-pantry-by-hand.md)): the name, state, one-food-once and amount rules are in `KungFood.Specs/Rules/Pantry/`; the use cases, the live notices and another household seeing nothing are in `KungFood.Integration.Tests/Pantry/` on real Postgres (the cascade on removing a household in `HouseholdsApart/PantryKeptApart`); `KungFood.Web.Tests/PantryOverTheApi.cs` is one test per endpoint and mapping and one row per problem, and `LiveShoppingListOverTheApi` holds the one test that the notice is named `pantry`; the journey is `StockingThePantryByHand.feature`. Pantry fit (issue 354, [ADR 0090](../doc/decisions/0090-pantry-fit-on-recipes.md)): the line rule is in `KungFood.Specs/Rules/Pantry/FittingARecipeToThePantry.cs` (and the planner's use of it in `Rules/Planning/PreferringThePantry.cs`), the two queries on Postgres in `KungFood.Integration.Tests/Pantry/ReadingWhatRecipesNeedFromThePantry.cs`, the endpoints in `PantryOverTheApi.cs`, the words, order and sentence in Vitest (`features/pantry/pantryFit.test.ts`), and the journeys in `WhatCanIMake.feature`. What is left after cooking ([ADR 0104](../doc/decisions/0104-what-is-left-after-cooking.md)): the used and left maths in `KungFood.Kitchen.Tests/PantryUseTests.cs`, which stocks are proposed and `PantryRules.SetStocks` in `KungFood.Specs/Rules/Pantry/ProposingWhatIsLeftAfterCooking.cs` and `SettingSeveralStocksAtOnce.cs`, one journey through the handlers (propose, set, undo, another household) in `KungFood.Integration.Tests/Pantry/UpdatingThePantryAfterCooking.cs`, the two endpoints in `PantryOverTheApi.cs`, and the sheet's step in Vitest (`features/pantry/WhatIsLeftAfterCooking.test.ts`, `pantryUse.test.ts`).

Household weights (issue 443, [ADR 0130](../doc/decisions/0130-household-food-weights.md)): the merge and the display are golden rows in `src/fixtures/kitchen/weights/household-weights.json` and `weight-view/` (Kitchen.Tests and Vitest both read the second), the plausibility and parsing rules and the basis on a recipe line are `KungFood.Specs/Rules/Foods/HouseholdFoodWeightRules`, the use cases on Postgres are `KungFood.Integration.Tests/Foods/CorrectingAFoodsWeight` (the table's scoping in `HouseholdsApart/HouseholdFoodWeightsKeptApart`), the endpoints are `KungFood.Web.Tests/FoodWeightsOverTheApi` and the dialog is `src/web/src/pages/RecipeCorrectWeight.test.ts`.
