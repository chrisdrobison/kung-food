# 0166: Food warnings and the week's pantry check follow a linked recipe: its foods count as foods of the line that links to it, at any depth for warnings and one level for the list

Date: 2026-12-22. Status: accepted.

## Context

Issue 533. A line can link to another recipe ([ADR 0115](0115-an-ingredient-line-links-to-a-recipe.md)), and the shopping list already takes that recipe's ingredients ([ADR 0123](0123-a-linked-recipes-ingredients-go-on-the-shopping-list.md)). Two features still read only a recipe's own lines. A satay that links a peanut sauce warned nobody with a peanut allergy ([ADR 0057](0057-foods-an-eater-does-not-eat.md)), was suggested for them and was accepted. "Leave out what the pantry has" ([ADR 0108](0108-leave-the-pantry-off-a-weeks-list.md)) put the flour of a linked dough on the list beside a full flour jar.

## Decision

1. **A linked recipe's foods belong to the line that links to it.** `LinkedFoods.IncludeLinkedFoods` (Domain) adds them to the line's own food, each food once per line, so a conflict's `lineIds` are always lines of the recipe that was read.
2. **Warnings follow links at any depth.** ADR 0122 and ADR 0123 stop at one level because a factor is for one link. A warning needs no factor, so a link that is `Not scaled` counts too. A visited set ends a loop.
3. **One set of foods decides every warning**: the recipe page, the week plan, `NightRules` in Suggest meals and `validate_week_plan`, the allergy refusal at accept, and the wish to avoid a food.
4. **Points still come from the recipe's own lines.** Variety, use-up and pantry first in Suggest meals are unchanged, so that pantry first agrees with the pantry fit on the recipe page, which does not follow links. `WeekProposalFacts.FoodsToAvoidByRecipe` is kept apart from `FoodsByRecipe` for this.
5. **One read.** `ListIngredientLinesWithLinkedAsync` returns the lines of the named recipes and of all they link to, with a recursive query. It runs only when some eater excludes a food.
6. **The week's list judges a linked recipe's lines by the one line rule**, one level deep as the list itself goes. `WeekPantry.FindLeftOutLines` walks the lines the way `ShoppingEntries.FromRecipe` does, with the same `FindLinkedRecipe`.
7. **The linking line is judged first.** When the pantry has its own food, such as ready-made pizza dough, the line stays off whole and the linked recipe's foods are neither judged nor named.

## Costs accepted

1. A warning does not say which linked recipe the food is in.
2. The recipe page reads the lines once more when someone in the household excludes a food.
3. Suggest meals can say "Pantry has the main foods" of a recipe whose linked recipe needs something.

## Not built

Naming the linked recipe in a warning; following links in a recipe read through a shared cookbook, where the linked recipe may not be shared with the reader; pantry fit following a link, on the recipe page and in the dialog that adds one recipe; nested links on the shopping list.

## Not chosen

1. **One level for warnings, as for the list.** An allergy two links away is as real as one link away, and nothing has to be multiplied.
2. **Linked foods in the points too.** Suggest meals and the recipe page would disagree on what is to buy.
