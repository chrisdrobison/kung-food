# 0059: Food warnings on the week plan

Date: 2026-12-11. Status: accepted.

## Context

Issue 223. A recipe page names who does not eat which of its foods ([ADR 0057](0057-foods-an-eater-does-not-eat.md)) and Suggest meals leaves such recipes out, but a meal planned by hand ([ADR 0051](0051-week-plan-by-hand.md)) showed nothing on `/plan`. This slice makes each planned meal say it. It changes no stored data and blocks nothing. It is not a safety system: it checks only the ingredient lines the catalogue recognises, and the plan says so.

## Decision

1. **The server decides.** Every answer that carries a week (read, add, change, place, remove, skip, accept a proposal, add to the shopping list) gives each planned meal `foodConflicts`, the same items as on the recipe read (`RecipeFoodConflictDetail`: eater id and name, food id and name, kind, line ids), and the week `householdAvoidsFoods` (true when any current eater keeps any food; removed later: see [0116](0116-food-warnings-carry-no-safety-caveat.md)). The web app never works out a conflict.
2. **Only the meal's own eaters.** A recipe meal gets the conflicts of its recipe's matched foods with the eaters planned for it who are in the household now. Leftovers get the conflicts of the recipe of the meal they are of, with the leftovers' own eaters (they may differ from the source's). Eating out and a meal whose recipe is gone get none. An eater removed from the household never warns.
3. **One function, one matcher.** `WeekPlanRules.View` takes the matched foods of each recipe by id and the roster, and calls `FoodConflicts.For` for each meal. The matcher is the catalogue's (`RecipeFoods.MatchedLines`), used through the same `FoodsByRecipe` helper that Suggest meals uses.
4. **One query for the week's lines, and none when nobody keeps a food.** The shared view-building helper in `PlanningHandlers` reads the roster it already reads; if no current eater has any food it reads nothing more. Otherwise it asks once for the ingredient lines of the recipes the week uses. The port gains `IRecipeRepository.ListIngredientLinesOfAsync(householdId, recipeIds)` beside `ListIngredientLinesAsync(householdId)`, a new method rather than an optional parameter so no existing call changes meaning; Postgres filters with `"RecipeId" = ANY(...)` under the household's row-level security and an empty list reads nothing. A week read does not load a library's lines, and there is no query per meal or per recipe.
5. **Wording and look on `/plan`.** (Added later: see [0088](0088-the-week-at-a-glance.md)) A meal row with conflicts lists them under its title, one line per food and kind, allergies first, in the words and grouping of the recipe page (`foodConflictNotices.ts` is the only place the sentences are made): "Contains peanut: Sam is allergic." and "Contains mushroom: Robin does not eat it." An allergy has the warning-triangle icon, a heavier border and bold text; an avoided food has the info icon and the lighter border, so the difference is not colour alone. The lines are a list named "Foods someone does not eat in Weeknight Dal", not an alert per row, so a week with many warnings does not shout. Long eater names wrap inside the row.
6. **The limits text** (the sentence from `foodLimits.ts` that the recipe page and the eaters' editor already show) appears once on `/plan`, under the week's meals, whenever `householdAvoidsFoods` is true, even when no meal warns. (Changed later: see [0116](0116-food-warnings-carry-no-safety-caveat.md): it is not shown.)
7. **Changing eaters** in a meal's Edit dialog saves and the row takes its warnings from the answer, as every other part of the row does. Nothing is guessed on the device.
8. **Nothing is blocked.** A meal with a conflict can be planned, moved and cooked. "Add to shopping list" and Suggest meals are unchanged; Suggest meals still counts every current eater, whoever eats on a given night.
9. **Offline.** The week as last read is kept as before and shows the warnings it had; a copy kept before this change has none and no limits text.

## Costs accepted

1. A line the catalogue does not recognise never warns, and a flat catalogue means "peanut" does not cover "peanut butter" (ADR 0057).
2. A week read now reads the roster's foods and, when anyone keeps one, the lines of the week's recipes and matches them in memory: one query that grows with the number of lines in the week's recipes, not the library.
3. Every handler that answers with a week now takes the food catalogue, and the answer to a change carries the warnings, so a change costs the same extra query as a read.
4. The week is not updated when another member changes an eater's foods; it shows on the next read.
5. A warning reflects the recipe as it is now, not as it was when the meal was planned.

## Not built

Blocking the plan, warnings on the shopping list and in cook mode, Suggest meals counting only each night's eaters, and a live update when another member changes an eater's foods.

## Not chosen

1. **Working out conflicts in the web app.** It would need the recipes' lines and the catalogue on the device, and two matchers would drift.
2. **A conflicts query per meal.** One query for the week's recipes does the same work.
3. **An alert per row.** A week can hold many meals; a named list is quieter and still read to a screen reader.
4. **Storing conflicts on the plan.** They would go stale when a recipe, the catalogue or an eater's list changed.

Added later: see [ADR 0166](0166-food-warnings-and-the-pantry-follow-a-linked-recipe.md) for the foods of a linked recipe.

Added later: see [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md). A meal on the week shows one short box per person; the full sentences are in its panel.
