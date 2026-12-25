# Cookbooks

Named, ordered collections of a household's recipes. Decisions: [ADR 0041](../../../doc/decisions/0041-cookbooks.md), [ADR 0101](../../../doc/decisions/0101-sections-in-a-cookbook.md), [ADR 0102](../../../doc/decisions/0102-suggested-sections.md), [ADR 0103](../../../doc/decisions/0103-likely-duplicates-in-a-cookbook.md), [ADR 0105](../../../doc/decisions/0105-suggested-tags.md), [ADR 0182](../../../doc/decisions/0182-a-shelf-of-covers-and-panels-for-a-cookbook.md).

## Rules

1. `Cookbook` (Domain) holds the recipe ids in no section and its `CookbookSection`s, each with its recipe ids; `RecipeIds` is the whole flat order, computed. Recipes do not know their cookbooks.
2. `CookbookRules` checks the name and description. `TextKey.BuildTextKey` (shared with `TagKey`) makes the name key, and `(HouseholdId, NameKey)` is unique.
3. `ICookbookRepository` is `CookbookRepository` over `Cookbooks`, `CookbookSections` and `CookbookRecipes`: household id on all, cascade from `Recipes` and from `Cookbooks`, a dense `Position` across the whole cookbook. Every change to places or sections takes the cookbook row lock and renumbers. `CookbookRecipes.SectionId` has no delete action: `RemoveSectionAsync` moves the recipes out first.
4. `CookbooksHandlers` answers create, update, delete, list, get, add and remove a recipe, make, rename and remove a section, set the order and the cover, mark recipes as different, and the cookbooks of a recipe. Only the household that has the cookbook makes, renames and removes a section; every such change touches `UpdatedAt`.
5. `AddRecipeToCookbook` passes the caller's account to `AddRecipeAsync`, so the place keeps who added the recipe and when; the archive restore passes none, and a reorder keeps both ([ADR 0099](../../../doc/decisions/0099-activity-of-a-shared-cookbook.md)).
6. An order is the recipes in no section and each section with its recipes: `CookbookRules.IsOrderOf` accepts it only when it holds every recipe and section of the cookbook once. Adding a recipe puts it last in no section; removing a section puts its recipes last in no section. A recipe is moved to another section only by `SetCookbookOrder` or `SetSharedCookbookOrder`, or by removing its section.
7. A section name is cleaned and checked as the cookbook's (`CleanName`, `FindNameProblem`) and is unique by key in its cookbook; at most `CookbookRules.MaxSections`.
8. `SuggestCookbookSections` asks a model (`ModelCaller`, capability `SuggestCookbookSections`) to sort the recipes in no section and writes nothing; with fewer than 2 such recipes it answers empty and asks no one. `SectionSuggestionReading` (Domain) guards the answer, and `SectionSuggestionPrompt` holds what the model is told and given (titles and tags, no ids).
9. `AddSuggestedCookbookSections` is all or nothing: `CookbookRules.IsSuggestionFor` (else `cookbook-sections-mismatch`), then the names (invalid, full, taken), then `AddSuggestedSectionsAsync`, which checks the same again under the row lock. Recipes keep who added them and when; only the household that has the cookbook does either.
10. `FindCookbookDuplicates` compares the cookbook's recipes by code and writes nothing: `CookbookDuplicates.Find` (Domain), which never links a pair the household marked as different, over `IRecipeRepository.ListFingerprintsByRecipeIdsAsync`, never `ListFingerprintsAsync`, whose limit could miss a recipe of the cookbook. Fewer than 2 recipes answers empty and reads none; no model is asked, and only the household that has the cookbook asks.
11. `SuggestCookbookTags` asks a model (capability `SuggestCookbookTags`) for tags and writes nothing; a cookbook with no recipe answers empty and asks no one. `TagSuggestionReading` (Domain) guards the answer by `RecipeTags` and `TagKey`, never its own copy of a tag rule, and `TagSuggestionPrompt` holds what the model is told and given (titles and tags, no ids). Accepting is `AddSuggestedCookbookTags` in the Recipes slice, not here.
12. Online only.
13. A cookbook has a `CookbookColour`. A new one, made or restored, gets `CookbookColours.PickLeastUsed` of the household's; `UpdateCookbook` with no colour keeps it.
14. The picture is `CookbookCovers.PickCover` (Domain) and nowhere else. `SetCookbookCover` takes only a recipe in the cookbook, or none; the choice is kept when the recipe is taken out and honoured again when it is back.
15. A list of cookbooks is read by `CookbookListingReading` and its covers by `CookbookCoverReading`, in a constant number of queries, and loads no full recipe. It names only households that have accepted a share.
16. `GetCookbook` says when each recipe was last cooked and each eater's verdict through `RecipeListingCooking`, as the recipe list does; the shared read never does.
17. `SetRecipesDifferent` marks or unmarks every pair among 2 to 50 recipes of the cookbook (`CookbookRules.IsDifferentMarkFor`, else `cookbook-duplicates-mismatch`). The pairs are the household's (`IDifferentRecipesRepository`), so they hold in every cookbook.

## Where things are

`CookbooksController`. Web app: `features/cookbook/` (data layer and components), `pages/CookbooksPage.vue` and `pages/CookbookPage.vue` (`/cookbooks`, `/cookbooks/:cookbookId`), and `RecipeCookbooks.vue` on the recipe page. `CookbookView.vue` is the page of a household's own cookbook; `useCookbookRecipes` holds its changes and their Undo, and `CookbookCover.vue` draws the book everywhere. A shared cookbook keeps its own page (`features/cookbookSharing/SharedCookbookView.vue`), which shares the header, the sections, the recipe panel and `useRecipePanelOfCookbook` with it.

In the web app:

- `GetCookbook` answers no cover, colour or sharing: the page reads them from `useCookbooksAndTagsStore`, so every change that can move them calls `announceRecipesChanged`. The automatic cover is never worked out in TypeScript.
- One panel is open at a time beside the page.
- Undo of a removal adds the recipe or section back, then saves an order that puts it where it was.
