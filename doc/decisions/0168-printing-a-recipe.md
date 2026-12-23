# 0168: Printing a recipe: the cookbook's print page for one recipe, with the amounts the recipe page shows

Date: 2026-12-22. Status: accepted.

## Context

Issue 539. [ADR 0151](0151-printing-a-cookbook.md) built printing a cookbook and left printing one recipe out. A member wants one recipe on paper as they are about to cook it: at the scale and in the units on their screen ([ADR 0129](0129-scale-modes-discrete-and-sublinear.md), [ADR 0131](0131-fixed-and-to-taste-scale-modes.md)).

## Decision

1. **A page, as for a cookbook.** `GET /api/households/{householdId}/recipes/{recipeId}/print` answers `text/html` to a household member, with `scale` (an exact amount, default 1), `units` (`Us`, `Metric`, `Grams` or `Ounces`, default `Us`) and `photos=false`. A scale that is not an exact amount above 0 is `recipe-scale-invalid` (400). Nothing is stored, so the scale may be as fine as the recipe page can work out (parts of up to 30 digits), not the million that saved scales stop at. The "Print" item of the recipe's menu sends the scale and units shown.
2. **The use case** is the query `GetPrintableRecipe` in the Recipes slice, which answers the current version with each ingredient line already worked out.
3. **The amounts are the recipe page's**, scale modes and all, worked out by `RecipeAmounts` (Domain) on the Kitchen engine: the C# counterpart of `describeShownIngredient` and `formatFactor` in the web app. `RecipeScaling.Scale`, which the MCP `get_recipe` answers with, applies no scale modes and does not change.
4. **Shared with the cookbook's page:** the recipe's markup (one component), the styles, the script, the headers and the choice of photo. The single recipe has no title page, contents or number; its title is the page's heading and its `<title>`, which becomes the PDF's file name.
5. When the scale is not 1, one line says so and that amounts written in the method are not scaled.

## Costs accepted

1. The rules for what a line shows exist twice, in C# and TypeScript. The maths under both is held by the shared golden fixtures; the wiring is not.
2. A line with no food or no amount is shown as the recipe page shows it, not always as it was written.

## Not built

Printing a recipe of a shared cookbook or from the public page, a linked recipe's own ingredients, scaling amounts written in the method, nutrition, scale modes in the MCP tools, a print button in cook mode, the web app page's own print styles.
