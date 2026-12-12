# Planning

The week plan. Decisions: by hand [ADR 0051](../../../doc/decisions/0051-week-plan-by-hand.md), week to shopping [ADR 0052](../../../doc/decisions/0052-shopping-list-from-a-week.md), leftovers [ADR 0053](../../../doc/decisions/0053-leftovers-in-the-week-plan.md), outcome [ADR 0054](../../../doc/decisions/0054-how-did-it-go.md), suggestions [ADR 0055](../../../doc/decisions/0055-suggest-meals-by-code.md), food warnings [ADR 0059](../../../doc/decisions/0059-food-warnings-on-the-week-plan.md), MCP tools [ADR 0063](../../../doc/decisions/0063-mcp-week-plan-tools.md).

## Rules

1. `WeekPlan` (Domain) is a Monday and its `PlannedMeal`s. Every change is a pure function in `WeekPlanRules`, applied inside one `IWeekPlanRepository.UpdateAsync` (an advisory lock per household and week; the week's meals rewritten; positions dense). `PlanningHandlers` answers every change with the whole week through its one view-building helper over `WeekPlanRules.View`.
2. A meal has no foreign key to a recipe, an eater or another meal. The title is copied when planned; a deleted recipe reads as `recipeGone`.
3. Leftovers are `PlannedMealKind.Leftovers` with `PlannedMeal.LeftoversOf`, a recipe meal of the same week: no recipe id, scale 1. After a change the handler runs `WeekPlanRules.ProblemWithLeftovers` and keeps nothing on a problem. `Remove` takes a source's leftovers with it. `AddPlannedMeal` may carry a source scale, set with `SetScale` in the same update.
4. `AddWeekToShoppingList`: `WeekShopping.Shares` sums exact scales per recipe (leftovers, eating out and gone recipes skipped), `ShoppingListRules.ReplaceRecipes` applies them in one shopping update, then `WeekPlanRules.AddedToShopping` sets `AddedToShoppingAt` in a second write to the other store.
5. Outcome: `SkipPlannedMeal` uses `ProblemWithSkipping`, `Skip` and `Unskip` (`PlannedMeal.SkippedAt`). Cooked comes from CookLog: the week read calls `ICookLogRepository.ListForPlannedMealsAsync` once and `View` gives each meal a `PlannedOutcome`.
6. `ProposeWeek` is a query and stores nothing. It gathers `WeekProposalFacts` for the pure `WeekProposer` (`WeekProposalScoring`, `WeekProposalReasons`); `Days` null means `WeekProposer.EmptyDays`. Matched foods come from one `IRecipeRepository.ListIngredientLinesAsync`, skipped when nobody has an exclusion.
7. `AcceptWeekProposal` adds picks with `WeekPlanRules.Add` in one update, all or none. One `ProposalPicksRefused` lists every refusal (the controller maps the first). Room on a day is checked inside the update. A pick's scale is typed text read by `CookLogRules.ScaleOf`; the sender sets `MaxPicks` (the MCP tool, 21).
8. Food warnings: `View` takes each recipe's matched foods and the roster and calls `FoodConflicts.For` with the meal's current eaters. The lines are read in one `ListIngredientLinesOfAsync`, only when some eater keeps a food.
9. Online only, no live notice, not in the archive.

## Where things are

`WeekPlansController` (`/week-plans/{monday}`, `/recipes/{id}/planned?from=`); `Mcp/PlanTools` with `WeekProposalReply` and `WeekPlanCommitReply`. Web app: `features/planning/` and `pages/PlanPage.vue`. `usePlanWeek.ts` holds the calls; `plannedMeals.ts` the places that keep leftovers after their source, `asks` and the banner words; `PlanPage.vue` counts waiting meals with the device's date.
