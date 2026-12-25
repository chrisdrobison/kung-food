# 0096: Saving a copy of a shared recipe: the copy is a new recipe of the household, with the other household's name and a link to the original

Date: 2026-12-16. Status: accepted.

## Context

Issue 368, the third slice of epic 27, on top of [ADR 0094](0094-sharing-a-cookbook-with-a-household.md) and [ADR 0095](0095-editing-a-shared-cookbook.md). A household that reads another household's recipe may want it as its own, to change, tag, cook and plan without changing the other household's recipe. The recipe's photo is kept as in [ADR 0033](0033-recipe-photos.md), and the export and restore of [ADR 0042](0042-export.md) and [ADR 0043](0043-bringing-an-archive-back-in.md) must carry what is new.

## Decision

1. **Who and what.** Any member of a household that has the share, to read or to edit, saves a copy with `POST .../shared-cookbooks/{cookbookId}/recipes/{recipeId}/copy`. The other household is not asked or told. The copy is what `SharedRecipe.Of` shows: title, yield, times, ingredients, steps, notes and the web address. It is a new recipe at version 1, saved by the person who pressed the button, created now, with no tags, cook log or earlier versions, in no cookbook. Saving again makes another copy.
2. **Made by one pure rule.** `RecipeCopy.Of` (Domain) starts from `SharedRecipe.Of`, so what a reader may not see is dropped in one place, gives a new id to every group, line and step, and points each step's links at the copy's lines. Amounts are the stored amounts, never recomputed.
3. **The attribution.** `Recipe.CopiedFrom` holds the household's name as it was then, the cookbook's id, the original's id and version, and when the copy was made. It is set once, like `Provenance`, and is in no version, so saving, restoring a version and renaming a tag keep it (`RecipeSaving` and `RestoreRecipeVersion` carry it over, as they do the provenance). It is five nullable columns of `Recipes`. A copy of a copy names the household it was copied from, because `SharedRecipe.Of` gives a reader no `CopiedFrom`.
4. **No foreign key** ties the copy to the other household, its cookbook or its recipe. Deleting the original or ending the share leaves the copy and its attribution.
5. **The photo.** Only when the original's photo is ready. The copy's photo is made from the WebP variant with the largest edge, never from `photo.Original`. The copy's photo is stored in the copier's household as its own blob, then recorded as a new photo in the state Processing, and `MakePhotoVariants` makes its sizes as for any photo. A photo that is still being made, has failed, or whose blob is missing gives a copy with no photo. The blob is stored before the recipe is added, so a failing blob store leaves no recipe; if adding the recipe or recording the photo fails, the stored blob is removed.
6. **The order of checks** is that of `GetSharedRecipe`: the share by the caller's household, then the cookbook, then the recipe in it, then the recipe. One private helper does it for the read, the photo read and the copy. No `Caller` is made for the other household.
7. **The answer** is 201 with the new recipe and the address of `GET recipes/{id}`, as `POST recipes` gives. `RecipeDetail.copiedFrom` has `householdName`, `cookbookId`, `recipeId` and `copiedAt`, and is absent for a recipe that is not a copy. The original's version is not in the API.
8. **Export and restore.** The recipe file holds `kungFood.copiedFrom` with the same members and the version; the format version stays 1, as older readers ignore a member they do not know. Restore reads it as strictly as the provenance: a missing or too long name, an id that is not an id or is empty, a version below 1 or a time that is not a time makes the recipe file unreadable.
9. **The web app.** The shared recipe has a button, Save a copy, for every reader, beside Edit for an editor, with an info button. The button is busy while the call runs and ignores a press meanwhile; a refusal is shown under it and the page stays; on success the copy opens at `/recipes/<id>`, the recipe is kept on the device with its attribution, and the side bar and the recipe list count again. The copy's page says "Copied from" and the household's name as a link to the shared recipe, under the title and above the web address line. Saving needs a connection.

## Costs accepted

1. The photo of a copy is a WebP of the original's largest size, not the uploaded file, so it is as sharp as the other household can already see it and no more.
2. The link in "Copied from" leads to "Recipe not found" once the share has ended or the original is gone, and the household's name is the name it had when the copy was made.
3. Nothing stops a household from saving the same recipe again, and nothing tells it that it has a copy.
4. The original's version is stored and shown nowhere. It is kept because what was copied cannot be found out later.

## Not built

Copying a whole cookbook, choosing a cookbook or tags while copying, saying that the household already has a copy, telling the household that has the recipe, bringing later changes of the original into the copy, proposing a change back (epic 34), adding a recipe to a shared cookbook, public pages, and the MCP tools.

## Not chosen

1. **Copying the uploaded photo.** It can hold where the picture was taken, and the other household was never given it.
2. **Leaving the original's version out.** Proposing a change back needs to know which version was copied, and it cannot be recovered later.
3. **A foreign key to the original.** The other household may delete the recipe or end the share at any time, and the copy must outlive both; a key would either forbid that or take the copy with it.
4. **Putting the attribution in the versions.** An edit or a restore would then change or lose it.
5. **Reusing the original's ids.** Two recipes would share line ids, and a later proposal or shopping mark could not tell them apart.
6. **A `Caller` for the other household.** As in 0094, a `Caller` is proof of membership.

Added later: see [ADR 0115](0115-an-ingredient-line-links-to-a-recipe.md).

Added later: the button is Save to your recipes, with no info button; a card saves with one press, and a toast says the copy does not follow later changes, see [0188](0188-a-shared-cookbook-in-the-apps-look.md).
