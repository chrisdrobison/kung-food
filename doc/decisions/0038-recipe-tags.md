# 0038: Tags on a recipe

Date: 2026-12-09. Status: accepted.

## Context

Issue 179. A household has no way to group its recipes ("weeknight", "vegetarian", "make ahead"). Search ([0037](0037-recipe-search.md)) finds a recipe by words, not by a label the member chose. Imported pages often carry keywords, a category and a cuisine that a member would otherwise retype.

## Decision

1. **What a tag is.** A label of 1 to 40 characters after trimming and collapsing every run of whitespace (line breaks included) to one space. No commas, no control characters. At most 20 per recipe, none repeated. The label is kept as typed.
2. **One rule for "the same tag".** `TagKey.Of(label)` in `KungFood.Domain/Recipes`: clean the label, decompose to FormD, drop non-spacing marks, recompose to FormC, lower-case invariant. "Café", "cafe" and "CAFÉ" are one tag. Every comparison (duplicate refusal, the filter, the household's tag list, search, the diff, the web app's suggestions and offline filter) uses this function or its port in `src/web/src/features/recipe/tags.ts`. The two are held to each other by tests on the same examples.
3. **Tags are recipe content.** They belong to the recipe, are kept in every version, show in the history ("Tag added: weeknight", "Tag removed: weeknight", reordering is not a change), and come back with a restore. A version saved before tags existed reads as having none. There is no household-wide tag table: a household's tags are the distinct tags on its recipes.
4. **Storage.** Two `text[]` columns on `Recipes`: `Tags` (labels as typed, in order) and `TagKeys` (the keys, same length, computed in C# when the recipe is written), both defaulting to the empty array, a GIN index `IX_Recipes_TagKeys`, and the check constraint `CK_Recipes_Tags` (at most 20 tags, as many keys as labels). Migration `AddRecipeTags`. Not a child table: a recipe is always read whole, the filter is one containment test the GIN index serves, and no tag has a life of its own. Not `citext` or a database-side key: the key needs accent folding the application already owns, and writing it from one function keeps one definition.
5. **The household's tags.** `GET /api/households/{householdId}/recipes/tags` answers `[{ label, count }]`, most used first, then by label. Own query (`ListRecipeTags`), own handler overload, the household-member policy, declared responses 200, 401 and 404. The route cannot be taken for a recipe id (a recipe id is a GUID). SQL, inside `InHouseholdAsync`:

   ```sql
   SELECT (array_agg(k.label ORDER BY r."CreatedAt" DESC, r."Id"))[1] AS "Label", count(*)::int AS "Count"
   FROM "Recipes" r CROSS JOIN LATERAL unnest(r."TagKeys", r."Tags") AS k(key, label)
   WHERE r."HouseholdId" = {householdId}
   GROUP BY k.key
   ```

   The label shown is the spelling on the most recently created recipe that has the tag. The final order is applied in C# (count descending, then label ignoring case, then ordinal) so it does not depend on the database collation.
6. **Filtering the list.** `GET .../recipes` gains a repeatable `tag` query parameter (0 to 10; more is `urn:kungfood:problem:recipe-tag-filter-too-many`, 400). A recipe is listed only when it has **all** the tags, compared by key. The list is `... WHERE "HouseholdId" = {id} AND "TagKeys" @> {keys}::text[]`. With only `tag` the list order is the plain one. With `q` as well, the search runs within the filtered set (the same containment test in the matching CTE). Each list item now carries `tags`.
7. **Search.** The search document gains the tags. In `RecipeSearchDocument`, `Tags` is the labels joined by line breaks; `Text` (the trigram text) is the title and ingredient lines as before, plus the tags after them only when there are any. The full-text vector adds the tags at weight B, with the ingredient lines. `RecipeMatchKind` gains `Tag` and the order that decides what a result says is title, tag, ingredient, note, step; the match text of a tag is its label. **No rebuild of existing search documents:** no recipe has tags yet, and for a recipe without tags the document and the vector are what they were. `RecipeSearchApproximation` (the in-memory fake) and the web app's offline search follow the same order.
8. **Wire.** `RecipeDetail`, `NewRecipe` and `UpdatedRecipe` get an optional `tags: string[]`; an update that leaves it out removes the tags, as it does for every part. `RecipeListItem` gets `tags`. `RecipeChangeKind` gets `TagAdded` and `TagRemoved` and `RecipeChangeDetail` a `tag`. Typed problems: `urn:kungfood:problem:recipe-tag-invalid` (400, with `field` such as `tags[2]` and `reason`: `too-long`, `too-many`, `has-comma`, `has-control-character`, `duplicate`) and `recipe-tag-filter-too-many` (400). Both are in [problems.md](../problems.md).
9. **Import.** The recipe page reader takes `keywords` (a comma separated string or an array), `recipeCategory` and `recipeCuisine` from structured data (JSON-LD and microdata), by code only. The draft carries `suggestedTags`: each value split at commas and cleaned, those over 40 characters or with control characters dropped, repeats (by key) removed, those that only repeat the title dropped (the same words, whatever their order, case or accents, leaving out words such as "easy" and "recipe"; a one-word dish such as "brownies" stays), at most 10, in the order keywords, categories, cuisines. A draft stored before this reads as having none. Text and file imports offer none. The review editor starts with them as ordinary tags, not marked as AI's, and the member removes what they do not want.
10. **The editor.** A "Tags" field: a labelled text input where Enter or a comma adds, chips with a remove button named "Remove tag <label>", and suggestions from the household's tags that start with or contain the typed text (case and accent blind, at most 8, tags already on the recipe left out), by mouse, touch or keyboard (arrow keys, Enter, Escape; combobox and listbox roles). Adding a tag the recipe has does nothing and says so quietly. Pasting "a, b, c" adds three. Backspace in an empty field does not remove the last chip (an easy slip, and the remove button is there). The household's tags are loaded once when the editor opens and are absent offline or on failure; the field still works. Changes are announced through the editor's one live region.
11. **The recipe view.** The tags are a list of links under the facts row, each to `/recipes?tag=<label>`. A recipe with no tags has no row.
12. **The recipe list.** Under the search box a "Filter by tag" group holds the household's tags with their counts as toggle buttons (`aria-pressed`), most used first; the first 12 show, then a "Show all tags" button. The chosen tags live in the address as repeated `tag` parameters next to `q`, so reload, back and a shared link work. Each row shows its tags as small text (not links). Added later: see [0085](0085-side-bar-leads-to-cookbooks-and-tags.md): the tags are in the side bar, a chip row and the Filter sheet, and leave the row. The status line reads for every combination ("3 recipes tagged weeknight.", "2 recipes match "lentl" tagged weeknight and vegetarian."); with no result it says so and "Clear search and filters" appears. A household with no tags shows no filter group.
13. **Offline.** The filter works on the kept list's stored tags, with the same "Searching the recipes kept on this device." notice as search; the tag list is counted from the kept recipes. A cached list from before tags existed has none, so nothing matches a tag until it is read again.
14. **The in-memory fakes** answer the same way (`RecipeSearchApproximation`, `RecipeTagApproximation`). Real Postgres behaviour (containment, the GIN index, the grouping, row-level security) is proved in the Integration tier.
15. **Feature code imports only `ui/` wrappers:** `AppTagInput` (chips, field, suggestions) and `AppToggleChip` (a pressed toggle with a count). Targets are 44 px, and nothing scrolls sideways at 360 px.

## Costs accepted

1. Two columns hold the same tags twice, and both must be written together; the check constraint catches a length mismatch, not a wrong key.
2. A tag has no rename or merge: renaming means editing each recipe. Added later: see [0072](0072-renaming-and-merging-tags.md).
3. The household's tag list reads every recipe's tags each time it is asked.
4. A suggested tag from an import is as good as the page's own keywords.

## Left for later

Renaming and merging tags (added later: see [0072](0072-renaming-and-merging-tags.md)), tag colours, tags on the shopping list or meal plan, "any of" filtering, and model-suggested tags (which would arrive as a Proposal the member accepts; added later for a cookbook's recipes: see [0105](0105-suggested-tags.md)).

## Not chosen

1. **A tag entity with its own table.** More joins and a lifecycle (rename, delete when unused) nobody asked for.
2. **A tag key generated by the database.** It would need `unaccent`, which is not immutable (see [0037](0037-recipe-search.md)).
3. **Rebuilding every search document in the migration.** Nothing to rebuild.
4. **Removing the last chip on Backspace.** Surprising on a small keyboard.
