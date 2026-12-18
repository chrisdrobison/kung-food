# 0115: An ingredient line links to a recipe: the link is stored on the line, loops are refused at save, deleting the recipe unlinks, restoring drops what no longer holds

Date: 2026-12-18. Status: accepted.

## Context

Issue 411, the first slice of epic 29 (sub-recipes): "1 batch pizza dough" can name the recipe Pizza dough. Everything that follows a link (scaling it with the line, its ingredients on the shopping list, "used in", cook mode) comes in later slices; this one is the link itself. The recipe's versions are snapshots ([ADR 0017](0017-recipe-versions-as-snapshots.md)), a delete removes the recipe and its history ([ADR 0029](0029-deleting-a-recipe.md)), a household that may edit a shared cookbook saves the owner's recipe ([ADR 0095](0095-editing-a-shared-cookbook.md)) and a copy of a shared recipe goes to another household ([ADR 0096](0096-saving-a-copy-of-a-shared-recipe.md)).

## Decision

1. **The link is a column of the line.** `SubRecipeId` on `RecipeIngredientLines`, nullable, with a foreign key to the recipe of the same household (`HouseholdId`, `SubRecipeId`) that sets only `SubRecipeId` to null when the recipe goes (`ON DELETE SET NULL ("SubRecipeId")`; the household column is part of the key and may not be null). A line links to at most one recipe and keeps its text, amount and parts exactly as before. The title of the linked recipe is never stored: a read works it out (`IngredientLine.SubRecipeTitle`, set by `IRecipeRepository.FindAsync` and by the save paths from the titles they already asked for), as the known food is.
2. **It is a member of the aggregate, the rules and the history** as `Recipes/README.md` rule 1 asks: an optional member of the snapshot (versions saved before read it as absent), and `RecipeDiff` gives one change kind, `IngredientSubRecipeChanged`, for a link added, changed or removed.
3. **The rules are a pure function** (`SubRecipes.Refusal`): the linked recipe must be a recipe of the household that owns the recipe being saved (`is not a recipe of this household`), may not be the recipe itself (`cannot be this recipe`) and may not use the recipe, directly or through other links (`already uses this recipe`). The handler asks the store for the titles of the recipes the lines name (which says which exist) and, for an update, for every link of the household as pairs of recipe ids (`ListSubRecipeLinksAsync`); the decision is the domain's. A refusal is `RecipeInvalid` at `ingredientGroups[i].lines[j].subRecipeId`, and the server's sentence for it is the one the editor shows at the line. A new recipe cannot be in a loop, so only an update reads the pairs.
4. **Two saves at the same moment that together make a loop are not guarded.** Each is checked against what is stored when it is read; the second to commit does not see the first. Guarding it would need a lock over the household's links for every save, for a case that needs two people editing two recipes in the same second.
5. **Deleting a recipe that others link to unlinks them by the foreign key.** The lines keep their text; those recipes get no new version, so their history still says the link was there. No handler code and no delete order are involved.
6. **Restoring a version keeps a link only where the rules still hold.** The restored recipe's links go through the same function against the household as it is now; a link to a recipe that is gone, or that now uses this one, is dropped and the restore goes on. A restore is never refused over a link.
7. **Shared cookbooks.** An editing household's save goes through `RecipeSaving` with the owner's household id, so the same rules apply against the owner's recipes. The shared editor has no menu item to link, change or remove a link, and sends the `subRecipeId` it read, so the save keeps the links. The server does not refuse a link added by an editing household. Reads of a shared recipe carry `subRecipe` (id and title); the web app shows it as text there, not a link, because the reader may have no right to the linked recipe. The title is shown to a reader whatever the cookbook holds.
8. **A copy drops the links** (`RecipeCopy.Of`): the copy is in another household, where the id is no recipe.
9. **Every other slice reads the line by its text**: food matching, weights, eater conflicts, pantry fit, the shopping list, the week plan, scaling, cook mode, export and archive restore, import and the MCP tools. `get_recipe` does not report links, and a `save_recipe` update replaces every line, so it drops them.
10. **The web app.** A line's menu has, before Remove, `Link a recipe`, or `Change the linked recipe` and `Remove the recipe link`; a dialog with one field, `Search recipes`, over the household's recipes without the one being edited; `Uses the recipe Pizza dough` under the line; on the recipe page a link `Recipe: Pizza dough` after the line. History says `Linked Pizza dough to a recipe`, `Changed the recipe Pizza dough links to` and `Removed the recipe link from Pizza dough`, naming the line as the other sentences do. A new recipe from an import has no menu item to link.

## Costs accepted

1. A loop made by two saves at once is stored. Everything that follows a link later must stop at one it has seen.
2. History keeps the link of a recipe that was deleted: the earlier version says it linked to a recipe the household no longer has, and the title of it is not known there.
3. A line cannot be linked to a recipe of another household, so a copy of a shared recipe loses the link and the member links it again to their own.
4. The title in a shared read is the title of a recipe the reader may not be able to open.
5. The loop check reads every link of the household on each update that has a link on one of its lines.

## Not built

Scaling the linked recipe with the line's amount (added later: see [ADR 0122](0122-a-linked-recipe-scales-with-its-line.md)), its ingredients on the shopping list, in pantry fit, in eater conflicts or in the week plan, opening it inside cook mode, "Used in" on its page, linking while importing, a model proposing links, links in the MCP tools and in the export and restore of an archive. A later slice that reads the links must walk them with a guard against loops, since the store can hold one (cost 1).

## Not chosen

1. **The link in a table of its own.** A line has at most one, and the foreign key on the line is all the delete rule needs.
2. **Dropping the link by a handler on delete.** It would have to find the recipes, save each and decide whether that is a version; the foreign key leaves them as they were.
3. **Storing the title with the link.** It would go stale at the first rename of the linked recipe.
4. **Refusing a restore that has a stale link.** The member wants the old text back; the link is a fact about now.
5. **Refusing a link in the shared editor on the server.** The editor only keeps what it read; a client that adds one is held to the same rules as the household's own.
