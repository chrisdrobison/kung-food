# 0053: Leftovers in the week plan

Date: 2026-12-11. Area: planning. Status: accepted.

## Context

Issue 211, a slice of the week planner ([plan 05](../plans/05-ai-mcp-and-planning.md)) after the week plan by hand ([ADR 0051](0051-week-plan-by-hand.md)) and the shopping list from a week ([ADR 0052](0052-shopping-list-from-a-week.md)). A member cooks a meal once and eats it again later in the week: "cook double on Tuesday, eat Thursday". The solver will later produce the same pairs. Out of scope: leftovers of a meal in another week, checking that the source's scale covers the leftovers, leftovers as lunch against dinner, proposing leftovers, the solver. No AI is involved.

## Decision

1. **A third kind of planned meal.** `PlannedMealKind.Leftovers`. A leftovers meal has `LeftoversOf`, the id of a recipe meal in the same week plan, and no recipe id of its own. Its scale is 1 and means nothing, as for eating out. It has eaters and a note like any meal and is changed, moved and removed like one. The title, the recipe and whether the recipe is gone are read from the source, so a leftovers meal is never out of step with it.
2. **"Follows".** A leftovers meal follows its source when it is on a later day, or on the same day at a later position. `WeekPlanRules.ProblemWithLeftovers` checks a whole plan, for every pair, and gives one of three problems: the source is not in the plan, the source is not a recipe meal, or the leftovers do not follow it. `Add` and `Place` are changed in the plan, then checked; a plan that fails is not kept. This one check covers adding leftovers before the source, moving leftovers before it, moving the source after any of its leftovers, and reordering a day so the leftovers come first. Positions stay dense.
3. **The same week only.** The week is the aggregate: one plan, one lock, one rewrite. A leftovers meal in another week would need two plans changed together, which this design avoids on purpose. The cost is Sunday's roast eaten on Monday, which cannot be planned as leftovers; the plan page says that leftovers are of a meal earlier in the same week when the member looks for it. Lifting this needs the leftovers link to name a week as well, and a change across two weeks.
4. **Adding leftovers and raising the source's scale are one change.** The add request may carry `sourceScale`, an exact fraction above 0. When present, the source meal's scale is set to it in the same `UpdateAsync` as the leftovers are added; when absent, nothing is raised. The server never picks a scale. A refused add (a bad scale, leftovers before the source) leaves the source as it was.
5. **The scale is offered, not enforced.** The web app shows the source's scale now and a field for the new one, filled in with exactly twice the current scale, and a choice to leave it as it is. Nothing is raised without the member confirming. Invariant 5 of the [domain model](../plans/02-domain-model.md), that the source's scale must cover its leftovers, is therefore half kept: the order is enforced, the cover is not. It is not checked from yields and eaters because the member decides the scale here; the solver slice computes it and will keep the whole invariant. (Added later, issue 312: a proposal's leftovers nights carry the source at scale 2 and accepting adds both together, so a proposal keeps the cover; leftovers by hand are as above.)
6. **Removing a source removes its leftovers.** In the same change and the same rewrite. The week read gives a recipe meal the ids of its leftovers (`leftoverIds`), so the page asks before it calls, and says how many go. Removing leftovers alone leaves the source and its scale as they are.
7. **A deleted recipe.** The source and its leftovers both read `recipeGone` and offer only Remove, as a recipe meal does. The page does not offer to plan leftovers of a meal whose recipe is gone; the server does not look the recipe up, so it does not refuse them.
8. **Shopping.** `WeekShopping.Shares` takes recipe meals only, so leftovers add nothing and the recipe goes on at the source's scale, the one the member raised. The plan-to-list dialog lists recipe meals only. Naming only leftovers is `no-recipe-meals-to-shop`.
9. **Storage.** `PlannedMeals.LeftoversOf`, a nullable `uuid`, and `CK_PlannedMeals_Kind` made to tie the kind to the columns: a recipe meal has a recipe and no `LeftoversOf`, eating out has neither, leftovers have `LeftoversOf` and no recipe. Migration `AddLeftoversOfToPlannedMeals`. There is no foreign key between meals: each change rewrites the whole week by deleting and inserting, and the domain check is what keeps a link whole.
10. **HTTP.** The existing endpoints. `POST week-plans/{monday}/meals` takes `kind: "Leftovers"`, `leftoversOf` and an optional `sourceScale`; `PUT .../meals/{id}` on leftovers ignores the scale; `PUT .../place` and `DELETE` keep their shapes. A meal reads with `leftoversOf` and `sourceDay` (leftovers), `leftoverIds` (a recipe meal with leftovers) and, for leftovers, the recipe id and title of the source. New problems, in [problems.md](../problems.md): `leftovers-source-invalid` (400, the source is eating out or leftovers) and `leftovers-before-source` (409, with `reason` `leftovers-before-source` or `source-after-leftovers`, saying which meal was moved). A source that is not in that week of that household, whatever the reason, is `no-such-planned-meal` (404), which is also what another household gets. A kind, recipe, `leftoversOf` and `sourceScale` that do not go together are `planned-meal-kind-invalid`.
11. **The web app.** "Add a meal" offers Leftovers when a recipe meal is on the same day or an earlier one, listing those meals by title and day; when none is, it says leftovers can be planned for a meal earlier in the same week. Each recipe meal has Plan leftovers, with a day select of its own day and later days. Both end in one step: the scale now, the new scale, and Leave the scale as it is. The Move dialog offers only the days and places that keep leftovers after their source, and shows the server's refusal if it still gets one. Removing a meal with leftovers asks first and says how many go. Offline, every new control is off like the rest of the plan.

## Costs accepted

1. Leftovers cannot be of a meal in another week.
2. The source's scale is not checked against the leftovers. A member can lower it afterwards, or plan leftovers and keep the scale, and the plan does not say the source no longer covers them.
3. A source that moves cannot pass its leftovers: the member moves the leftovers first. One call moves one meal.
4. Leftovers of a meal whose recipe was deleted can still be added by a client that tries; the page does not offer it.

## Left for later

Leftovers across weeks, a scale check from yields and eaters, leftovers as lunch against dinner, proposing leftovers and the solver (issue 19). (Added later: proposing leftovers is built, see ADR 0076, issue 312.)

## Not chosen

1. **A foreign key from a leftovers meal to its source.** The week is rewritten as a whole; a key would make the order of the delete and the insert matter for nothing the domain check does not already keep.
2. **The server doubling the source's scale.** The brief for the solver is to compute it; by hand it is the member's call.
3. **A separate call to raise the scale.** Two calls could leave leftovers planned and the scale unchanged, or the reverse, if the second failed.
4. **Moving leftovers along with a source that moves.** It hides what the move does; refusing says why.

Added later: "Add a meal" is a side panel, where Leftovers is disabled with the reason behind an info button, see [0208](0208-add-a-meal-is-a-side-panel.md).

Added later: see [0692](0692-leftovers-and-something-else.md). Leftovers may name no meal, and Add a meal plans those at once.
