# Tests

Test behaviour, not code ([hard rule 2](../CLAUDE.md#hard-rules)). The tiers, fastest first. All run with TUnit through `dotnet test --project <folder>`.

| Tier | Project | Needs Docker | What it proves |
|---|---|---|---|
| Architecture | [`KungFood.Architecture.Tests`](KungFood.Architecture.Tests/README.md) | no | The dependency and layout rules hold |
| Kitchen | [`KungFood.Kitchen.Tests`](KungFood.Kitchen.Tests/README.md) | no | Quantity maths, golden tables, properties |
| Food weights | [`KungFood.FoodWeights.Tests`](KungFood.FoodWeights.Tests/README.md) | no | The USDA weights script on an invented USDA-shaped folder |
| Specs | [`KungFood.Specs`](KungFood.Specs/README.md) | no | Use cases through the bus, with in-memory fakes |
| Imaging | [`KungFood.Imaging.Tests`](KungFood.Imaging.Tests/README.md) | no | The image processor on real photos and hostile files: upright variants, colour, limits |
| Models | [`KungFood.Models.Tests`](KungFood.Models.Tests/README.md) | no | The model gateway and the provider libraries against a stand-in chat client and a local chat-completions server (`KungFood.StandIns`): typed and non-conforming answers, unavailable, usage and price, the two answers an import asks for, no model call |
| Page fetcher | [`KungFood.PageFetcher.Tests`](KungFood.PageFetcher.Tests/README.md) | no | The page fetcher's guards: address classification, redirects, size, time, content type and robots.txt, against a local server |
| Recipe pages | [`KungFood.RecipePages.Tests`](KungFood.RecipePages.Tests/README.md) | no | The recipe page reader on saved pages: JSON-LD in its awkward shapes, microdata, pages with no recipe, hostile text |
| Documents | [`KungFood.Documents.Tests`](KungFood.Documents.Tests/README.md) | no | The PDF and Word text reader on files the tests build: lines in order, tables, no text layer, damaged, password, page, text and zip-bomb limits |
| Web host | [`KungFood.Web.Tests`](KungFood.Web.Tests/README.md) | no | The API host in process: routes, protection, OpenAPI |
| Integration | [`KungFood.Integration.Tests`](KungFood.Integration.Tests/README.md) | yes | Adapters and flows against the AppHost's real Postgres and blob store |
| Acceptance | [`KungFood.Acceptance`](KungFood.Acceptance/README.md) | yes, and Chromium | A person's journey in a real browser against the whole system the AppHost starts |

[`KungFood.Testing`](KungFood.Testing/README.md) is a library, not a tier: fakes and port contracts shared by Specs, Imaging and Integration. `KungFood.StandIns` is the other library: stand-ins for outside services (an OpenID Connect provider playing Google, and a small web site serving the pages a test gives it, which the API fetches over loopback), shared by Integration and Acceptance. It references nothing of ours. [`KungFood.Imaging.Measurement`](KungFood.Imaging.Measurement/README.md) is a console harness for time and memory, not a test project. Photos for the image tests are in [`fixtures/images`](fixtures/images/SOURCES.md).

The web app has its own tier: Vitest for stores, the Kitchen port, pages and `ui/` components, run with `npm run test` in `src/web` ([web README](../src/web/README.md)). It writes a JUnit report that CI uploads. The commands for every tier are in [CLAUDE.md](../CLAUDE.md#commands).

## Rules

1. A project under `tests/` may reference only what the architecture tests allow: Specs reference no data source, EF Core, Npgsql or Aspire, and Testing references only ports and the domain (`DependencyRules`). A port whose adapter needs no infrastructure has its contract run in its own project, as Imaging does, so no Docker is needed. Acceptance references only the AppHost and the stand-ins, which reference nothing of ours, and never touches the database (`AcceptanceRules`).
2. An empty test project fails `dotnet test`, so a project is added by the slice that adds its first test.

In-memory repositories (Specs and Web.Tests) answer a search with `KungFood.Testing.RecipeSearchApproximation`: a case- and accent-insensitive substring over the title, ingredient lines, notes and steps, with the same title, ingredient, note, step rule for the match. It has no typo tolerance and no word forms, so everything that depends on those (a misspelling, "tomatoes" finding "tomato", ranking, quotes and minus, the stored document being rewritten) is proved in the Integration tier against real Postgres, and the Vitest tier covers the offline substring search in the web app ([ADR 0037](../doc/decisions/0037-recipe-search.md)).

`KungFood.Testing.RecipeTagApproximation` answers the household's tag list for the in-memory repositories, and `RecipeSearchApproximation` also filters by tag keys and matches a tag before an ingredient. Containment, the GIN index and row-level security of tags are proved in Integration (`RecipeTagsUnderRowLevelSecurity`, `RecipesOverTheApi`), and the tags journey in Acceptance (`TaggingRecipes.feature`).

`KungFood.Testing.InMemoryCookbookRepository` keeps cookbooks for Specs and Web.Tests; it reads through the recipe repository so a deleted recipe leaves every cookbook, as the cascade does. Row-level security, the unique name index and both cascades are proved in Integration (`CookbooksUnderRowLevelSecurity`), and the journey in Acceptance (`CollectingRecipesInCookbooks.feature`) ([ADR 0041](../doc/decisions/0041-cookbooks.md)).

Cook log (issue 194, [ADR 0045](../doc/decisions/0045-cook-log.md)): `KungFood.Testing.InMemoryCookLogRepository` keeps entries for Specs and Web.Tests and forgets them when their recipe is gone, as the cascade does. `KungFood.Specs/CookLog/` records, reads, changes and separates households; Postgres, row-level security and the cascade are proved in Integration (`CookLogUnderRowLevelSecurity`, `CookLogOverTheApi`), and the journey in Acceptance (`KeepingACookLog.feature`).

Shopping list (issue 200, [ADR 0048](../doc/decisions/0048-shopping-list.md)): `KungFood.Testing.InMemoryShoppingListRepository` holds one list per household for Specs and Web.Tests. Specs cover the issue's seven acceptance points, Kitchen.Tests the summing rule from `src/fixtures/kitchen/shopping/`, Web.Tests the endpoints, Integration.Tests row-level security and a round trip, and `ShoppingForARecipe.feature` one journey.

Export (issue 188): `KungFood.Specs/Export/` checks the JSON-LD of two invented recipes against files in `Export/Expected/` and the archive's entries, manifest, versions, cookbooks, collisions and photos; `KungFood.Web.Tests/ExportOverTheApi.cs` opens the zip, reads the file back through `IRecipePageReader` and writes the zip to a body that refuses synchronous IO (`AsyncOnlyStream`). The in-memory recipe repository keeps versions so the archive has them.

Bringing an archive back in (issue 190, [ADR 0043](../doc/decisions/0043-bringing-an-archive-back-in.md)): `KungFood.Specs/Archives/` builds zips with `ArchiveFiles`, brings a household's export into a second household and compares each recipe's JSON-LD apart from ids and dates (`ComparableRecipeFile`), and checks twice-adds-nothing, same title with other content, cookbooks, photos through the pipeline, unreadable files and every guard (`RefusingAnArchive`). `KungFood.Testing.InMemoryArchiveRestoreRepository` keeps restores. `KungFood.Web.Tests/ArchiveRestoresOverTheApi.cs` drives the real controller (202, 400, 413, 404, 401, reads that are asynchronous only, `AsyncOnlyReadStream`). Integration holds `ArchiveRestoresUnderRowLevelSecurity` and a round trip over the API (`Recipes/ArchiveRestoresOverTheApi.cs`); Acceptance has two more scenarios in `TakingRecipesOut.feature`.

Integration also covers the food catalogue (`FoodCatalogueInPostgres`): the seed loaded once, read-only for the app role, search by another name of a food, and the rebuild after a seed change. Acceptance has one journey for it in `SearchingRecipes.feature`.
