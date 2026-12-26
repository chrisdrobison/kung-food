# 0195: MCP set_recipe_tags

Date: 2026-12-25. Status: accepted.

## Context

An assistant could change a recipe's tags only through `save_recipe` ([ADR 0064](0064-mcp-save-recipe.md)), which replaces the recipe whole. To change a tag it had to send back every ingredient line as text, which the server reads again: an amount the parser misreads is saved wrong, step links are lost, and every line and step gets a new id. So retagging many recipes over MCP risked their amounts.

## Decision

1. **`set_recipe_tags`** takes `id` and `tags`, and changes nothing else in the recipe. It is listed only for a token or connection with `ChangeRecipes` and requires it by `McpAccessPolicy.ChangeRecipes`, as `save_recipe` does. No new permission and no migration. Hints: not read-only, not destructive, idempotent, closed world.
2. **`tags` is the whole list.** A tag left out is removed and an empty list removes them all; a call without `tags` is refused, so a forgotten argument never clears them. The rules for a tag are the editor's (`RecipeFactsBuilder.BuildTags`), and a refusal names the tag by its place.
3. **It saves as renaming a tag does.** `SetRecipeTags` goes through `SaveTagsAsync` in `RecipesHandlers`: the stored recipe with other tags is its next version, so lines, steps, their ids and links are untouched, and history and restore carry the change. The tags the recipe has already make no version. The save is `RecipeSavedBy.TagsOnly`, so the activity of a cookbook does not count it ([ADR 0099](0099-activity-of-a-shared-cookbook.md)).
4. **No version is asked for.** `search_recipes` gives the tags and not the version, and a save that meets another is tried again on the recipe as it is then, so only tags can be overwritten.
5. **The answer** gives the recipe's id, title and version, its tags now and the tags it had before, so the assistant can say what changed or put it back.
6. **`save_recipe` keeps its `tags`**, for a new recipe and a whole change; its description points to this tool.

"AI proposes, people approve" is met as in [0064](0064-mcp-save-recipe.md): by the permission the member gave the token and the confirmation their client asks. No quantity is read or written.

## Costs accepted

1. A tag someone adds between the assistant's read and its call is removed by the call. The version before is in the history, and the answer names the tags it replaced.
2. Retagging many recipes is one call for each, and one version each.
3. The version history does not say an assistant made the change, as for `save_recipe`.

## Not chosen

1. **Adding and removing single tags.** Two lists with rules for a tag in both, for a case the whole list covers.
2. **Many recipes in one call.** A change of that size should be proposed and then committed ([plan 05](../plans/05-ai-mcp-and-planning.md)), which one recipe at a time does not need.
