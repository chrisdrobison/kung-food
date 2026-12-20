# 0110: Similar foods: hand-written groups let a to-buy line name a like food the pantry has

Date: 2026-12-17. Status: accepted.

## Context

Issue 362, a slice of epic 24, after the pantry fit ([ADR 0090](0090-pantry-fit-on-recipes.md)) and the curated substitutes ([ADR 0092](0092-curated-substitutes.md)). Of the 629 catalogue foods, 365 have no row in the substitutes table, so a line of salmon with trout on the shelf says only "To buy". [Plan 06](../plans/06-shopping-pantry-collaboration.md) proposed embedding similarity inside a food category.

## Decision

1. **Groups written by hand, not embeddings.** `Pantry/similar-foods.json` (Domain, embedded, read by `SimilarFoods.Curated`) is a list of groups, each two or more catalogue foods that do much the same job in a dish. It was written for this project, group by group, and copied from no source. The catalogue is small and fixed, so the groups are written once and reviewed with the code that reads them: no model, no vector store and no threshold. The category alone is too coarse (potato and cucumber are both vegetables). A food with nothing alike is in no group; a food may be in several. Groups, and the foods in each, are written closest first.
2. **Checks.** `TheSimilarFoods` checks that every food is in the food list, that a group has two or more foods and no food twice, and that no two groups hold the same foods. That the foods are alike is review's.
3. **The fit.** `RecipePantryFit.Of` names similar foods only on a line that ends to buy with no usable substitute row, which includes a food whose rows cannot be used now. A similar food must be on hand (have or low); out, or a staple the pantry does not list, does not count. At most 2 are named, in the order of the groups and then of the foods in each, once each.
4. **Eaters.** `GetRecipePantryFit` reads the household's eaters and takes every food any eater has as an allergy or to avoid out of the groups (`SimilarFoods.Without`) before the next one on hand is looked for. A food made from one of them is not looked for.
5. **A hint, not a substitute.** The line stays `ToBuy`, its food stays in `Missing`, and the counts, the order and status of "What can I make", the ticks in Add to shopping list and the planner do not change. `RecipeLineFit` and `RecipeLineFitDetail` gain `Similar`, the foods' names, empty when none. Only `GET /pantry/recipes/{recipeId}` carries it; the list reads none.
6. **On screen.** The recipe page keeps the mark "To buy" and shows "Similar: trout", or "Similar: trout and mackerel", under the food's name in small muted type. The recipe list shows nothing new.

## Why

A table checked in is read by a pure function, tested without a host, and ships with the food list, as for the substitutes. A line that is to buy is still to buy: how to use the other food, and how much, is left to the cook.

## Costs accepted

1. The eater check goes by catalogue food, as for substitutes: someone who lists only fish is still offered a food made from it.
2. A like food may bring in an allergen or meat the food does not have, and is named all the same, as for substitutes; people know their own allergies.
3. Amounts and use-by dates are not looked at.
4. The groups are not tested by cooking.
5. The recipe's card in the list does not show the hint.

## Not built

Similar foods on the recipe list, in the planner, cook mode, the shopping list or MCP, how to use the similar food or how much, a household's own groups, embeddings, and a model's suggestion (its own issue in epic 24). A model's suggestion was added later: see ADR 0113.

Added later: the file moved to `src/KungFood.Domain/Data/`, see [0153](0153-reference-data-in-one-folder.md).
