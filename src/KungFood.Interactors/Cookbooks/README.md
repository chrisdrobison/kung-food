# Cookbooks

Named, ordered collections of a household's recipes. Decision: [ADR 0041](../../../doc/decisions/0041-cookbooks.md).

## Rules

1. `Cookbook` (Domain) holds its recipe ids in order. Recipes do not know their cookbooks.
2. `CookbookRules` checks the name and description. `TextKey.Of` (shared with `TagKey`) makes the name key, and `(HouseholdId, NameKey)` is unique.
3. `ICookbookRepository` is `CookbookRepository` over `Cookbooks` and `CookbookRecipes`: household id on both, cascade from `Recipes` and from `Cookbooks`, a dense `Position`.
4. `CookbooksHandlers` answers create, update, delete, list, get, add and remove a recipe, set the order, and the cookbooks of a recipe.
5. `AddRecipeToCookbook` passes the caller's account to `AddRecipeAsync`, so the place keeps who added the recipe and when; the archive restore passes none, and a reorder keeps both ([ADR 0099](../../../doc/decisions/0099-activity-of-a-shared-cookbook.md)).
6. Online only.

## Where things are

`CookbooksController`. Web app: `features/cookbook/` (data layer and components), `pages/CookbooksPage.vue` and `pages/CookbookPage.vue` (`/cookbooks`, `/cookbooks/:cookbookId`), and `RecipeCookbooks.vue` on the recipe page.
