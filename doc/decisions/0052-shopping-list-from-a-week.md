# 0052: Shopping list from a week

Date: 2026-12-11. Status: accepted.

## Context

Issue 209, a slice of the shopping list ([plan 06](../plans/06-shopping-pantry-collaboration.md)) that joins it to the week plan ([ADR 0051](0051-week-plan-by-hand.md)): the recipes of a planned week go onto the list in one step. It is the hand-made form of "accepting a plan produces the shopping list". Out of scope: subtracting what the pantry holds, staples, leaving out single ingredient lines, taking a week's recipes off the list in one step, keeping the list in step when the plan changes later, and counting eaters. No AI is involved.

Added later: see [ADR 0108](0108-leave-the-pantry-off-a-weeks-list.md): subtracting what the pantry holds, for a week.

Added later: see [ADR 0176](0176-the-list-beside-the-week.md): single things can be left out, each meal remembers the scale it was added at, a preview changes nothing, and a side panel replaces the dialog.

## Decision

1. **One command, one change.** `AddWeekToShoppingList(householdId, monday, mealIds)` is handled by `PlanningHandlers`: the week is the thing acted on, its answer carries the week, and it is the plan the member is looking at. It reads the week, takes the named meals that are recipe meals, reads their recipes and applies every recipe to the list in one `IShoppingListRepository.UpdateAsync`. The list's version rises by one and one live notice is sent ([ADR 0049](0049-live-shopping-list.md)), so other devices read the list once. The change is the existing `ShoppingListRules.ReplaceRecipe`, folded over the recipes by `ReplaceRecipes`; there is no second merge.
2. **A recipe goes on once, at the sum of its meals' scales.** `WeekShopping.Shares` sums the exact `Rational` scales of the named meals of one recipe (1x on Tuesday and 2x on Friday is 3x) and keeps the plan's order. The list keeps one share per recipe ([ADR 0048](0048-shopping-list.md), point 5), so two shares of one recipe would replace each other; the sum is the only form that counts both. Nothing is rounded. Each line is added at that scale with none left out, and lines of the same catalogue food merge with what is on the list by the existing rules.
3. **Replacing an earlier share.** A recipe that is already on the list has its share replaced, as adding it from the recipe page does. The answer names those recipes (`replacedRecipeIds`) and the dialog says so before confirming, from a read of the list made when it opens. The cost: a member who added the recipe by hand with lines left out gets those lines back, and a checked item fed only by that recipe is replaced by an unchecked one. The dialog says this in its line.
4. **What is skipped and what is refused.** Eating-out meals and meals whose recipe is gone are skipped, and the answer says how many recipes went on (`recipesAdded`). A meal id the week does not have (another week, another household, or made up) refuses the whole change as `no-such-planned-meal` (404), so a stale dialog cannot add a part of what the member saw. A selection that is empty, or whose meals add no recipe, is `no-recipe-meals-to-shop` (400). A week that is not a Monday is `week-invalid`. Nothing is changed in any refusal.
5. **The week remembers.** `WeekPlans.AddedToShoppingAt` (a nullable `timestamptz`, migration `AddWeekPlanAddedToShoppingAt`) is set to the time of the change, and the week read carries it as `addedToShoppingAt` (null when never added). It is the time of the last add, whichever meals it held, and adding again moves it. It does not say which meals went on or whether the list has since changed.
6. **Two stores, two writes.** The list and the week are separate repositories. The list is changed first and the notice sent; then the week is marked. If the second write fails, the list is right and the week does not say so, and the member sees the failure although the recipes went on; adding again replaces the shares and puts it right. A transaction across both stores was not worth its coupling for a line of text.
7. **HTTP.** `POST /api/households/{h}/week-plans/{monday}/shopping-list` with `{"mealIds": [...]}`, household member policy, answers 200 with `{recipesAdded, replacedRecipeIds, shoppingListVersion, week}`; `week` is the whole week as read, so the page shows the time without another read.
8. **The web app** (`features/planning/`). (Added later: see [0088](0088-the-week-at-a-glance.md)) `/plan` has Add to shopping list, off with a reason when offline or when the week has no recipe meal that can be added. The dialog lists the days with their recipe meals, each ticked unless its day is before the device's today; shows a line for each recipe that will be replaced and, for a recipe planned more than once among the ticked meals, the summed scale it goes on at; Confirm is off when nothing is ticked or while the list is being read. After success it says how many recipes were added and links to `/shopping`. The week shows when it was added. Online only; the dialog reads the list straight from the API without touching the list the shopping page keeps ([ADR 0050](0050-offline-shopping-list.md)); after a change, a list already held by the app is read again so the page does not show an older one.

## Costs accepted

1. A week added twice does not add twice: the second add replaces the shares of the first.
2. A recipe added by hand with lines left out has them back after the week replaces it.
3. The added time can say "added" for a plan that has changed since; the list is not kept in step with the plan.
4. If the week cannot be marked after the list changed, the list is right and the week does not say so.
5. The dialog's "will be replaced" line is read when it opens; a change by another member in between is replaced the same way, without the line having said so.

## Left for later

Subtracting what the pantry holds, staples, taking a week's recipes off the list in one step, keeping the list in step with changes to the plan, and counting eaters.

## Not chosen

1. **One call per meal.** It raises the version once per recipe and notifies the household once per call.
2. **A share per meal.** The list keeps one share per recipe, and adding it again would replace the first.
3. **Ignoring an unknown meal id.** A dialog open on an older plan would add less than it showed, without saying.
4. **A new read for what is on the list.** `GET shopping-list` already carries each contribution's recipe id.
