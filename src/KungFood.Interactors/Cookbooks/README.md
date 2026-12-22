# Cookbooks

Named, ordered collections of a household's recipes. Decisions: [ADR 0041](../../../doc/decisions/0041-cookbooks.md), [ADR 0101](../../../doc/decisions/0101-sections-in-a-cookbook.md), [ADR 0102](../../../doc/decisions/0102-suggested-sections.md), [ADR 0103](../../../doc/decisions/0103-likely-duplicates-in-a-cookbook.md), [ADR 0105](../../../doc/decisions/0105-suggested-tags.md).

## Rules

1. `Cookbook` (Domain) holds the recipe ids in no section and its `CookbookSection`s, each with its recipe ids; `RecipeIds` is the whole flat order, computed. Recipes do not know their cookbooks.
2. `CookbookRules` checks the name and description. `TextKey.BuildTextKey` (shared with `TagKey`) makes the name key, and `(HouseholdId, NameKey)` is unique.
3. `ICookbookRepository` is `CookbookRepository` over `Cookbooks`, `CookbookSections` and `CookbookRecipes`: household id on all, cascade from `Recipes` and from `Cookbooks`, a dense `Position` across the whole cookbook. Every change to places or sections takes the cookbook row lock and renumbers. `CookbookRecipes.SectionId` has no delete action: `RemoveSectionAsync` moves the recipes out first.
4. `CookbooksHandlers` answers create, update, delete, list, get, add and remove a recipe, make, rename and remove a section, set the order, and the cookbooks of a recipe. Only the household that has the cookbook makes, renames and removes a section; every such change touches `UpdatedAt`.
5. `AddRecipeToCookbook` passes the caller's account to `AddRecipeAsync`, so the place keeps who added the recipe and when; the archive restore passes none, and a reorder keeps both ([ADR 0099](../../../doc/decisions/0099-activity-of-a-shared-cookbook.md)).
6. An order is the recipes in no section and each section with its recipes: `CookbookRules.IsOrderOf` accepts it only when it holds every recipe and section of the cookbook once. Adding a recipe puts it last in no section; removing a section puts its recipes last in no section. A recipe is moved to another section only by `SetCookbookOrder` or `SetSharedCookbookOrder`, or by removing its section.
7. A section name is cleaned and checked as the cookbook's (`CleanName`, `FindNameProblem`) and is unique by key in its cookbook; at most `CookbookRules.MaxSections`.
8. `SuggestCookbookSections` asks a model (`ModelCaller`, capability `SuggestCookbookSections`) to sort the recipes in no section and writes nothing; with fewer than 2 such recipes it answers empty and asks no one. `SectionSuggestionReading` (Domain) guards the answer, and `SectionSuggestionPrompt` holds what the model is told and given (titles and tags, no ids).
9. `AddSuggestedCookbookSections` is all or nothing: `CookbookRules.IsSuggestionFor` (else `cookbook-sections-mismatch`), then the names (invalid, full, taken), then `AddSuggestedSectionsAsync`, which checks the same again under the row lock. Recipes keep who added them and when; only the household that has the cookbook does either.
10. `FindCookbookDuplicates` compares the cookbook's recipes by code and writes nothing: `CookbookDuplicates.Find` (Domain) over `IRecipeRepository.ListFingerprintsByRecipeIdsAsync`, never `ListFingerprintsAsync`, whose limit could miss a recipe of the cookbook. Fewer than 2 recipes answers empty and reads none; no model is asked, and only the household that has the cookbook asks.
11. `SuggestCookbookTags` asks a model (capability `SuggestCookbookTags`) for tags and writes nothing; a cookbook with no recipe answers empty and asks no one. `TagSuggestionReading` (Domain) guards the answer by `RecipeTags` and `TagKey`, never its own copy of a tag rule, and `TagSuggestionPrompt` holds what the model is told and given (titles and tags, no ids). Accepting is `AddSuggestedCookbookTags` in the Recipes slice, not here.
12. Online only.

## Where things are

`CookbooksController`. Web app: `features/cookbook/` (data layer and components), `pages/CookbooksPage.vue` and `pages/CookbookPage.vue` (`/cookbooks`, `/cookbooks/:cookbookId`), and `RecipeCookbooks.vue` on the recipe page.
