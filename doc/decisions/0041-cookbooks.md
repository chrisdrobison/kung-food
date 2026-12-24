# 0041: Cookbooks

Date: 2026-12-09. Status: accepted.

## Context

Issue 186. Tags ([0038](0038-recipe-tags.md)) group recipes by a label, but a household also wants a named, ordered collection ("Sunday dinners", "Christmas", "Mum's recipes") to read through in a chosen order. A recipe may be in any number of cookbooks.

## Decision

1. **What a cookbook is.** An aggregate in `KungFood.Domain/Cookbooks`: id, name, optional description, created and updated times, and the ids of its recipes in the cookbook's own order, none repeated, at most 500. The name is trimmed with every run of whitespace made one space, 1 to 80 characters; the description is at most 500 characters, and blank means none.
2. **One rule for "the same name".** The name key is `TextKey.Of(name)` in `KungFood.Domain/Text`: the function that was `TagKey.Of`, moved to a shared place. `TagKey.Of` and `RecipeTags.Clean` now call it, so tags and cookbooks cannot drift apart. "Café Nights" and "cafe  nights" are one name. Names are unique per household by key.
3. **Membership lives on the cookbook.** A recipe does not know its cookbooks, so saving a recipe never touches them and recipe versions and their history are unchanged. Deleting a recipe takes it out of every cookbook; deleting a cookbook keeps its recipes.
4. **Storage.** Tables `Cookbooks` (HouseholdId, Id, Name, NameKey, Description, CreatedAt, UpdatedAt; unique index `IX_Cookbooks_HouseholdId_NameKey`) and `CookbookRecipes` (HouseholdId, CookbookId, RecipeId, Position; primary key on the first three; check `CK_CookbookRecipes_Position`; foreign keys to `Cookbooks` and to `Recipes`, both `ON DELETE CASCADE`). Positions are rewritten densely from 0 on every change. Both tables carry `HouseholdId` with row-level security enabled and forced and the `household_isolation` policy, written in the migration `AddCookbooks` beside the tables. Changes to the recipes of one cookbook take a row lock on the cookbook first so two changes cannot interleave.
5. **Use cases** (slice `Cookbooks`, one `CookbooksHandlers`): create, update (name and description), delete, list (id, name, description, recipe count), get one (its recipes in order, shaped as the recipe list's items: id, title, tags, photo), add a recipe (to the end; already there is a success that changes nothing), remove a recipe (not there is a success that changes nothing), set the order (the full list; refused unless it is exactly the cookbook's current recipes), and the cookbooks of a recipe. A recipe or cookbook of another household reads as not found. Results are FluentResults.
6. **HTTP.** `CookbooksController`, household member policy:

   | Route | Answers |
   |---|---|
   | `GET /api/households/{h}/cookbooks` | 200 `[{id, name, recipeCount, description?}]` |
   | `POST .../cookbooks` | 201 with `Location`, a list item |
   | `GET .../cookbooks/{id}` | 200 `{id, name, description?, recipes: [recipe list items]}` |
   | `PUT .../cookbooks/{id}` | 200 a list item |
   | `DELETE .../cookbooks/{id}` | 204 |
   | `PUT .../cookbooks/{id}/recipes/{recipeId}` | 204 |
   | `DELETE .../cookbooks/{id}/recipes/{recipeId}` | 204 |
   | `PUT .../cookbooks/{id}/order` body `{recipeIds}` | 204 |
   | `GET .../recipes/{recipeId}/cookbooks` | 200 `[{id, name}]` |

   Problems (in [problems.md](../problems.md)): `no-such-cookbook` (404), `cookbook-name-invalid` (400, `reason` `blank` or `too-long`), `cookbook-name-taken` (409), `cookbook-description-too-long` (400), `cookbook-order-mismatch` (409), `cookbook-full` (409). A missing recipe is the existing `no-such-recipe`.
7. **The web app.** On a wide screen Cookbooks is an entry of its own in the left navigation, after Recipes, and is the current entry on `/cookbooks` and `/cookbooks/:cookbookId`. The phone's bottom bar has no room for a sixth entry, so there cookbooks are reached from a "Cookbooks" link beside the recipe list's heading (hidden on a wide screen) and those routes keep the Recipes tab current. Added later: see [0085](0085-side-bar-leads-to-cookbooks-and-tags.md): on a phone the way is "Edit cookbooks" in the Filter sheet. The list page shows each cookbook with its description and recipe count, a "New cookbook" dialog (name, description) and, when there are none, a sentence saying what a cookbook is. A cookbook page shows the name and description, Edit (the same dialog), Delete (a confirmation that says the recipes are kept), and the recipes in order as rows like the recipe list's, each with a remove button and a drag handle. Reordering reuses the editor's pattern: `AppSortable` and `AppDragHandle` for mouse and touch, Alt with the up or down arrow on the handle for the keyboard, `moveDelta` from the editor, focus kept on the moved handle, and one polite live region saying "X moved to position 2 of 5." or "X is already first." The order is sent as it changes, in turn, with a quiet "Saved"; a refusal puts the recipes back as the server last had them and says so. "Add recipes" opens a dialog with the list's search box (the same query) where recipes already in the cookbook show as added. The recipe page shows the cookbooks the recipe is in as links and a "Cookbooks" panel of checkboxes, with an inline "New cookbook…" field, saving at once and announcing each change. (Added later: see [0086](0086-ingredients-first-and-one-line-editor.md): the cookbook page's actions are in menus, the order is changed in its own mode, and the recipe page opens the Cookbooks dialog from its menu.)
8. **Online only.** Cookbooks are read from the server each time and kept nowhere on the device. Offline, a cookbook page says it needs a connection and the recipe page leaves the Cookbooks control out.
9. **Tests.** Each behaviour once (issue 245): pure rules on the domain directly; the use cases on real Postgres in the Integration tier, with row-level security, the unique index and both cascades; the HTTP edge in process, one test per mapping; Vitest on both pages, the dialogs, keyboard reordering with its announcement, restore on failure and the offline states; one Gherkin journey.

## Costs accepted

1. Getting one cookbook reads the household's recipe list and filters it by the cookbook's ids. Fine for a household's few hundred recipes; a join would be the change if that grows.
2. The order is replaced whole, so two members reordering at once: the second is refused (409) and the page reloads the cookbook.
3. A cookbook is not available offline.
4. A recipe's membership is not part of its versions, so restoring a version does not change cookbooks.

## Left for later

Sections inside a cookbook, covers, sharing outside the household, filtering the recipe list by cookbook, search matching cookbook names, and export.

## Not chosen

1. **Cookbook ids stored on the recipe.** Every cookbook change would be a recipe edit and a new version.
2. **A dedicated sort column on `Recipes`.** A recipe is in many cookbooks, each with its own order.
3. **Fractional positions.** Dense positions rewritten under a lock are simple and the cap is 500.

## Addendum, 2026-12-14: filtering the recipe list by cookbook (issue 295)

1. **The query.** `GET .../recipes` takes an optional `cookbook` (an id) beside `q` and `tag`; all that are given must hold. `ListRecipes.CookbookId` reaches `ListAsync` and `SearchAsync`, which keep a recipe only when `CookbookRecipes` holds it for that cookbook and household, inside the search's top 50 rather than after it. A cookbook the household does not have, another household's included, is refused as `no-such-cookbook` (404), as every other cookbook id is; it is not an empty list.
2. **The address.** The recipes page keeps the choice in `?cookbook=<id>` next to `q` and `tag`, so a filtered list survives a reload and can be linked. Something in `cookbook` that is not an id is no filter. The cookbook page does not link to the filtered list: it already shows its recipes, in order.
3. **The chooser.** A "Filter by cookbook" select (Any cookbook, then the cookbooks by name) under the search box, left out when the household has no cookbooks. Added later: see [0085](0085-side-bar-leads-to-cookbooks-and-tags.md): the side bar, the chip row and the Filter sheet. "Clear search and filters" clears it too.
4. **Offline.** The cookbook list and the filtered list are read from the server and never from the device, so a saved list could not honour the filter and a wrong list is not shown. Offline the chooser is disabled with "Cookbooks need a connection."; an address that holds a cookbook shows that line and no list, and never falls back to the on-device search. Searching and tags offline are unchanged.

Added later: a household can share a cookbook with another household to read, see [0094](0094-sharing-a-cookbook-with-a-household.md).

Added later: a cookbook can be divided into sections made by hand, so the order is the recipes in no section and then each section, see [0101](0101-sections-in-a-cookbook.md).

Added later: see [ADR 0182](0182-a-shelf-of-covers-and-panels-for-a-cookbook.md): a cookbook has a colour and a cover picture, and its page works through side panels.
