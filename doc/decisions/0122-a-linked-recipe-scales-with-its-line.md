# 0122: A linked recipe scales with its line: the factor is worked out exactly in the Kitchen engine from the line's amount and the recipe's yield, and the browser multiplies it

Date: 2026-12-18. Status: accepted.

## Context

Issue 427, the second slice of epic 29 (sub-recipes). A line that links to a recipe ([ADR 0115](0115-an-ingredient-line-links-to-a-recipe.md)) asks for some amount of it: "2 cups pizza dough" against a recipe that makes "4 cups". The shopping list, pantry fit, eater conflicts and the week plan all need to know how much of the linked recipe that is, so this slice settles the number once, on the server, and shows it on the recipe page. It is the same maths as scaling from an ingredient ([ADR 0106](0106-scale-from-an-ingredient.md)): an amount over an amount within one dimension; what is new is how a line's amount meets a recipe's yield.

## Decision

1. **`SubRecipeScale.Factor(line quantity, line food, yield amount, yield unit)` in Kitchen** gives the exact factor or nothing. A range line counts its low end, a range yield its low end (the yield's `Amount`), an approximate line its amount.
2. **No factor** for a line with no amount, to taste, or zero.
3. **A weight or a volume**: the line's unit and the yield's unit words (read with `IngredientLineParser.FindUnit` on the trimmed text) are of one dimension: line amount over yield amount, both in the base unit. A volume against grams, or a weight against "6 servings", has none.
4. **A count that counts batches**: a count with no unit whose food starts with the word `batch`, `batches`, `recipe` or `recipes` is its own factor, whatever the yield.
5. **A count that counts what the yield counts**: a count with no unit, a yield with an amount, and the yield's unit words in a row in the food, each matching ignoring case and a final `s` or `es`: the count over the yield amount. Decision 4 is checked first, so "1 batch pie crust" against "2 pie crusts" is 1.
6. **Anything else has none**: a count against a weight yield, words that do not match, a measured line against a yield in words only, a recipe with no yield (unless decision 4 applies).
7. **The line carries it, never stored.** A read of a recipe gives each linked line the linked recipe's yield (`IngredientLine.SubRecipeYield`, with the title) and `IngredientLine.SubRecipeScale` works the factor out from it, as `EstimatedWeight` is. `IRecipeRepository.ListLinkedAsync` replaces the titles lookup and gives title and yield for the household's own recipes, so a read and the response to a save agree. A line whose recipe the household lacks still loses the link.
8. **The API** gives `subRecipe.scale`, an exact `Fraction`, omitted when there is none. A shared cookbook's read carries it; the web app does not show it there. A history comparison leaves it out.
9. **The web app does not repeat the maths.** On the recipe page (the household's view) a linked line multiplies the server's factor by the page's own scale. When that is a scale the app keeps, the link reads `Recipe: Pizza dough, at 2×` (the words `factorWords` gives any factor) and opens the recipe with `?scale=<n>/<d>`. A line with an amount and no factor reads `Recipe: Pizza dough`, `Not scaled` and an info button, `Why not scaled`, whose popover says the three cases above in one sentence. A line with no amount is as before.
10. **The linked recipe's page takes the query** as its scale (kept on the device like any scale), drops it from the address and shows it with the controls it has. A query that is not a scale is dropped and ignored.

## Costs accepted

1. The yield is read for every linked recipe on every read of a recipe that has links, though only the title was before.
2. A yield in words that are not the food's words ("1 pie", "9-inch pie") gives no factor; the member sees `Not scaled`.
3. The word list for a batch is fixed, in English.
4. The link carries a scale the member may have changed by hand on the linked page; opening it from the link sets it again.

## Not built

The shopping list, pantry fit, eater conflicts and the week plan following a link; nested links (the links of a linked recipe are not followed); cook mode; "Used in"; scaling in the shared recipe view or the public page; MCP and archive; a guard for two saves that make a loop.

## Not chosen

1. **A TypeScript port of the rules.** The browser never works the factor out; it multiplies the server's by its own scale, as it does for quantities, so a second set of rules and its golden fixtures would only be able to disagree.
2. **The member, or a model, choosing the yield unit by hand.** A line that does not match says so; a model would be a guess at arithmetic ([hard rule 3](../../CLAUDE.md#hard-rules)).
3. **A weight for a count line through food weights.** A count against a weight yield stays unscaled until a slice asks for it.
4. **Following nested links.** A factor is for one link; walking links needs the loop guard ([ADR 0115](0115-an-ingredient-line-links-to-a-recipe.md), cost 1).
5. **Remembering that a scale came from a link.** The scale is the page's own once it is kept.

Added later: see [ADR 0166](0166-food-warnings-and-the-pantry-follow-a-linked-recipe.md): food warnings follow a link.
