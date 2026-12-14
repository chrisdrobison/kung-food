# 0072: Renaming and merging tags

Date: 2026-12-14. Status: accepted.

## Context

Issue 299. [ADR 0038](0038-recipe-tags.md) left renaming and merging tags for later and accepted that a rename meant editing each recipe. A household that wrote "weeknight" on twelve recipes and "Weeknight dinner" on five has to open seventeen editors to tidy them. Out of scope: "any of" filtering, deleting a tag everywhere, tag colours.

## Decision

1. **One command, renaming and merging.** `RenameTag(Caller, From, To)` in `KungFood.Application/Recipes/`, handled by the one `RecipesHandlers`. `From` is found by `TagKey` (case, accents and spacing ignored). `To` is cleaned and must pass `RecipeTags.NameFault`: not blank, at most 40 characters, no comma, no control character. Repeating another tag is not a fault; it is a merge.
2. **Same name means one tag.** When another tag of the household has the key of `To`, the two become one and the survivor keeps the spelling the household already shows for it, whatever case was typed. A recipe that has both keeps its own spelling of the survivor once; a recipe with only the old tag gets the survivor's label. Renaming to the same key only changes the spelling ("weeknight" to "Weeknight"). `RecipeTags.Rename` is the pure rule, and the web app's `renameTagIn` ports it for the copies kept on the device.
3. **A new version per recipe, not an in-place edit.** Tags are recipe content ([0038](0038-recipe-tags.md) item 3): kept in every version, shown in the history and brought back by a restore. An in-place update would leave old versions naming the old tag, so restoring one would bring it back, and the history would not show why a recipe's tags changed. So each recipe that has the tag is saved through `ReplaceAsync` as its next version, by the member who renamed, with the old tag removed and the new one added in its history. That also writes the search document in the same transaction, so the filter, the household's tag list and search follow with no new SQL and no rebuild. A recipe that does not have the tag is not touched, nor is its version.
4. **Not one transaction.** Each recipe is saved on its own, with the version it was read at; a recipe changed meanwhile is read again, up to three tries, and then the command answers `RecipeChanged` (409). The rename is safe to ask again: recipes already changed no longer have the old tag and are skipped, so a failure part way is finished by repeating it. The cost is that a crash in the middle leaves some recipes renamed and some not until it is repeated.
5. **Wire.** `POST /api/households/{householdId}/recipes/tags/rename` with `{ from, to }`, the household-member policy, answers 200 `{ label, count }` (the surviving tag and how many recipes have it now), 400 `urn:kungfood:problem:tag-name-invalid` (with `reason`: `blank`, `too-long`, `has-comma`, `has-control-character`), 404 `urn:kungfood:problem:no-such-tag` (no recipe of the household has it; another household's tag is the same answer), 401, and 409 `recipe-changed`. A route literal, not the tag in the path, because a label can hold a slash or a dot. `TagProblem` gains `Blank`, which no recipe's own tags can have. Both problems are in [problems.md](../problems.md). Other households are never read or written: every call is scoped to the caller's household like the rest of the slice.
6. **Where it is in the app.** On the recipe list, under "Filter by tag", where the household's tags are already shown: a quiet "Rename a tag" button opens a small form with the tag to rename (a select of the household's tags) and the new name, with one sentence of hint. It needs a connection: offline the button is disabled and says "Renaming a tag needs a connection." A chosen filter in the address follows the new name. The feature code uses `ui/AppSelect`, `AppField` and `AppButton` only.
7. **Offline copies.** After a rename the web app rewrites the tags in the list and in every recipe kept on the device with `renameTagIn`, so the offline filter and tag counts match the server. A kept recipe's version is not changed there; the editor reads the recipe from the server first, so a stale version cannot be saved.
8. **Not a model's job, and not on MCP.** No tool is added: the rename is a member's tidy-up in the app. A token cannot do it.

## Costs accepted

1. A rename makes one version per recipe, so a tag on a hundred recipes adds a hundred versions and a hundred search-document writes in one request, one transaction each.
2. A member sees "Tag removed" and "Tag added" in each history, not one "renamed" line.
3. Merging is not undoable as one step; each recipe's history has its restore.
4. The household's tags are read once to find the old tag and again for the answer.

## Left for later

Deleting a tag everywhere, "any of" filtering, tag colours, and renaming from a recipe's own tag links.

## Not chosen

1. **A single SQL update of `Tags`, `TagKeys` and the search rows.** One transaction and faster, but it duplicates the key and search-document rules in SQL and leaves old versions naming the old tag.
2. **A tag in the path** (`PUT .../tags/{label}`). Labels hold slashes, dots and accents.
3. **Refusing a name another tag has.** Merging is what people want when they spot "weeknight" and "Weeknight dinner" side by side; a refusal would send them back to editing each recipe.
