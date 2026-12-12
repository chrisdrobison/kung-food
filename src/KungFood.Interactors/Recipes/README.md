# Recipes

The recipe aggregate: create, read, update, list, search, tags, versions, delete. Decisions: versions [ADR 0017](../../../doc/decisions/0017-recipe-versions-as-snapshots.md), saving an import [ADR 0024](../../../doc/decisions/0024-saving-an-import-with-provenance.md), delete [ADR 0029](../../../doc/decisions/0029-deleting-a-recipe.md), yield and times [ADR 0035](../../../doc/decisions/0035-yield-times-and-notes.md), search [ADR 0037](../../../doc/decisions/0037-recipe-search.md), tags [ADR 0038](../../../doc/decisions/0038-recipe-tags.md).

## Rules

1. A new fact on a recipe goes in four places: the aggregate, `RecipeRules`, an optional member of `RecipeSnapshot` (old versions read it as absent) and `RecipeDiff`. Then history and restore carry it. Yield, times and notes are columns of `Recipes` (`YieldAmount`, `YieldAmountTo`, `YieldUnit`, `PrepMinutes`, `CookMinutes`, `TotalMinutes`, `Notes` as `text[]`, with a check on the minutes). `YieldReader` (Domain) reads an import's yield words; `ServingsScale` (Kitchen, ported to TypeScript on the same fixtures) gives the servings factor.
2. Tags: `RecipeTags.FirstFault` in `RecipeFactsBuilder` validates `Recipe.Tags`, and `TagKey.Of` compares them. The row has `Tags` and `TagKeys` (`text[]`, GIN on the keys). `ListRecipes.Tags` (at most 10) reaches `ListAsync` and `SearchAsync` as keys. `ListRecipeTags` is its own query (`IRecipeRepository.ListTagsAsync`). `RecipeDiff` gives `TagAdded` and `TagRemoved`.
3. Search is the same `Handle` as the plain list: blank is `ListAsync`, over 200 characters is `SearchTooLong`, otherwise `SearchAsync` (best first, at most 50), then the photos are added. `RecipeSearchDocument.From` builds the texts (tags at weight B, `RecipeMatchKind.Tag`); `AddAsync` and `ReplaceAsync` write the `RecipeSearch` row. `RecipeListing.Match` becomes `RecipeListItem.match`.
4. The in-memory repositories search by substring (`RecipeSearchApproximation`). Typos and word forms are tested in Integration only.
5. A read adds what other slices know and stores none of it: known foods and weights ([Foods](../Foods/README.md)), food conflicts (Eaters), the photo, the cook log summary.
6. `CreateRecipe` with an `importId` stamps `RecipeProvenance` from the import, never from the request (`AiModel` when a model filled anything), refuses an AI-filled draft as `ImportNeedsAiReview` unless `aiReviewed`, and marks the import saved in one conditional update.
7. `DeleteRecipe` works in this order: find the import (`FindByRecipeAsync`), remove the recipe, `MarkRecipeDeletedAsync`, remove the snapshot blob. The stores share no transaction, so deleting again finishes a crashed delete. The server asks no confirmation and answers 204.
8. `GetScaledRecipe` (the MCP `get_recipe`) scales with `RecipeScaling` over the Kitchen engine.

## Where things are

`RecipeBuilder`, `RecipeFactsBuilder`, `RecipeIdentities` here; `RecipesController`. Web app: `features/recipe/` ([web README](../../web/README.md)). `tags.ts` ports `TagKey`; `ui/AppTagInput.vue` and `ui/AppToggleChip.vue` are the tag wrappers, used by `editor/TagsEditor.vue`, `RecipeFactsRow.vue` and `pages/RecipesPage.vue`. In the editor, pasting several lines into an ingredient line is read by `pastedBlock.ts` (headings become groups); one Undo, or Ctrl or Cmd with Z until the member types, removes exactly what that paste made.
