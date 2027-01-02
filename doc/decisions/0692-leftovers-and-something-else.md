# 0692: Leftovers without a meal, and something else on a day

Date: 2027-01-02. Area: planning, web app. Status: accepted.

## Context

Issue 692. Leftovers needed a recipe meal earlier in the same week ([ADR 0053](0053-leftovers-in-the-week-plan.md)), so "Thursday is leftovers night" or Sunday's roast on Monday could not be planned. A day held only a recipe, eating out or leftovers, not "Frozen pizza" or "Dinner at Mom's".

## Decision

1. **Naming the meal is optional for leftovers.** `leftoversOf` may be absent. Such leftovers have no title, recipe, source day or food warnings, and no order to keep. `sourceScale` needs `leftoversOf`.
2. **Leftovers that name a meal keep every rule of ADR 0053.** Plan leftovers on a recipe meal, and the leftovers nights of a proposal, still name their meal.
3. **In Add a meal, Leftovers is one press**, like Eating out, on any day. It no longer asks which meal. The link is made from the meal.
4. **A fourth kind, `Custom`**, with a title of 1 to 100 characters once trimmed and with inner white space collapsed, kept in its own column. No recipe, scale 1. It has eaters and a note and is moved, swapped and removed like any meal. A title that is missing or too long is `planned-meal-title-invalid`.
5. **The web app calls it Something else**, and fills the title with the searched words unless a recipe matches them.
6. **Names.** Leftovers that name no meal are "Leftovers" everywhere; something else is its title. Tonight takes a recipe with no answer, then leftovers, then something else, then eating out.

## Costs accepted

1. Neither adds anything to the shopping list or has allergy warnings.
2. Something else cannot be renamed; it is removed and added again.
3. Neither can be added over MCP; `get_week_plan` and `update_week_plan` read, move and remove them.
4. Leftovers planned without a meal cannot be given one later.
5. Rolling the migration back deletes both kinds of row, which the older rule refuses.

## Not chosen

1. **Eating out with a note** for something else. It would say "Eating out" for a dinner at home, and the calendar and Tonight would too.
2. **The note as the title.** A meal then cannot have both a name and a note, and the note has another limit.
3. **Asking which meal, with a way to skip the question.** Most leftovers nights are planned without one in mind, and the link has its own button.
