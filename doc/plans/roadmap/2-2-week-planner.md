# Week planner

Phase 2, item 2. [Epic 19](https://github.com/Kung-Food/kung-food/issues/19). Constraints, solver, explanations, leftovers.

## Built

- A week plan filled by hand, one per household and week (starting Monday), online only ([ADR 0051](../../decisions/0051-week-plan-by-hand.md), issue 207).
- A meal is a recipe at a scale, eating out, leftovers or something else the member names, with eaters and a note, moved by mouse, touch and keyboard ([ADR 0051](../../decisions/0051-week-plan-by-hand.md)).
- A week's recipes go on the shopping list in one step ([ADR 0052](../../decisions/0052-shopping-list-from-a-week.md), issue 209).
- Leftovers of an earlier recipe meal of the same week are planned by hand, after their source, with the source's scale offered ([ADR 0053](../../decisions/0053-leftovers-in-the-week-plan.md), issue 211).
- Leftovers that name no meal are planned on any day in one press, and something else is planned under a typed title ([ADR 0692](../../decisions/0692-leftovers-and-something-else.md), issue 692).
- A planned recipe meal asks "How did it go?" after its day, and the answer is a cook log entry or "not cooked" ([ADR 0054](../../decisions/0054-how-did-it-go.md), issue 213).
- Suggested meals for the empty days of a week, picked by code from verdicts, time since cooked and last week, shown with reasons and alternates and added only on accept ([ADR 0055](../../decisions/0055-suggest-meals-by-code.md), issue 215).
- Foods an eater does not eat (allergy or avoided, by catalogue food) are kept per eater, named on a recipe and left out of suggested meals ([ADR 0057](../../decisions/0057-foods-an-eater-does-not-eat.md), issue 219).
- A planned meal on `/plan` names what its own eaters do not eat ([ADR 0059](../../decisions/0059-food-warnings-on-the-week-plan.md), issue 223).
- Each night asked for in Suggest meals carries who eats (default everyone) and an optional time limit in minutes; the points count only the night's eaters ([ADR 0076](../../decisions/0076-the-week-solver.md), issue 309).
- A recipe is never proposed for a night when an eater of that night is allergic to or avoids a food in it, or when it takes longer than the limit ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- A recipe is never proposed for a night when one of its eaters refused it at both of their last two verdicts ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- The time limit counts prep plus cook for a recipe with no total time ([ADR 0210](../../decisions/0210-a-nights-time-limit-uses-the-shown-time.md), issue 631).
- Accepting a proposal, and `commit_week_plan`, refuse a plan with a meal whose eaters include someone allergic to a food in it, all or nothing, each meal named with the eater and the food ([ADR 0076](../../decisions/0076-the-week-solver.md), issue 310).
- Accepting a proposal, and `commit_week_plan`, only warn of the other faults: an avoided food, over a day's time limit, refused at the last two verdicts ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- Adding or changing a meal by hand is not refused ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- The week is chosen as a whole by a deterministic beam search in the Domain, not day by day ([ADR 0076](../../decisions/0076-the-week-solver.md), issue 311).
- The solver gives points for variety across protein groups and for fresh foods two meals share, counting the meals the week already holds ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- The solver breaks ties by a hash of the recipe id and the week's Monday, so a large library is drawn from differently each week ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- A suggested meal's reasons name the shared food and the protein group not yet in the week ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- In the Suggest sheet and `propose_week_plan` a person keeps picks and asks for the rest again ([ADR 0076](../../decisions/0076-the-week-solver.md), issue 312).
- Kept picks stay, count for variety and overlap, and are refused when they break the rules of their night ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- In the Suggest sheet and `propose_week_plan` a person asks for a number of leftovers nights: each is of an earlier pick one to three days before, which is cooked at double scale ([ADR 0076](../../decisions/0076-the-week-solver.md), issue 312).
- Accepting adds the leftovers meal after its source, checked for its own eaters against that recipe like any meal ([ADR 0076](../../decisions/0076-the-week-solver.md)).
- A request carries up to 12 preferences for the week, which the solver keeps by points that outweigh the others and never against a night's rules ([ADR 0077](../../decisions/0077-preferences-for-the-week.md), issue 323).
- A preference is a minimum or maximum of meals of a kind (a tag, a protein group or meatless), a kind on a given day, a food to use, or a food to avoid ([ADR 0077](../../decisions/0077-preferences-for-the-week.md)).
- The answer says for each preference whether the week meets it, and a pick says it was asked for ([ADR 0077](../../decisions/0077-preferences-for-the-week.md)).
- The Suggest sheet shows each preference as met or not met and sends them back on "Suggest others" ([ADR 0077](../../decisions/0077-preferences-for-the-week.md)).
- A member writes wishes in their own words, up to 500 characters, offered when a model is configured and the budget is not spent ([ADR 0078](../../decisions/0078-wishes-for-the-week.md), issue 313).
- A model reads the wishes into preferences and night limits, and code drops what the household's tags, the catalogue and the rules do not allow ([ADR 0078](../../decisions/0078-wishes-for-the-week.md)).
- The Suggest sheet lists what it understood of the wishes (each removable), the parts not understood in the member's words and any wishes that disagree ([ADR 0078](../../decisions/0078-wishes-for-the-week.md)).
- Nothing of the wishes applies until Suggest and nothing is saved ([ADR 0078](../../decisions/0078-wishes-for-the-week.md)).
- Wishes in words have no MCP tool, since a member's own assistant already writes `preferences` ([ADR 0078](../../decisions/0078-wishes-for-the-week.md)).
- In the Suggest sheet and `propose_week_plan` a member can ask to prefer what the pantry has: "Shop freely" (the default, the pantry is not read), "Use the pantry" or "Avoid the store" (`off`, `some`, `most`) ([ADR 0083](../../decisions/0083-pantry-first-suggestions.md), issue 337).
- Preferring the pantry takes a few night points off a recipe for each main food the pantry lacks: not spices, oils, baking staples or water, unless the pantry lists one as out ([ADR 0083](../../decisions/0083-pantry-first-suggestions.md), [ADR 0090](../../decisions/0090-pantry-fit-on-recipes.md)).
- Preferring the pantry never removes a recipe, breaks a night's rules or outweighs a wish, and says "Pantry has the main foods" or "Pantry has all but leek" when true ([ADR 0083](../../decisions/0083-pantry-first-suggestions.md)).
- The pantry choice is offered only when the pantry has a food on hand, applies to one request and is not remembered ([ADR 0083](../../decisions/0083-pantry-first-suggestions.md)).
- Use-by dates of the pantry add week points for using food in time ([ADR 0091](../../decisions/0091-use-by-dates.md), issue 356).

## Not built

- Vegan.
- Skipping a night.
- Cost.
- Cuisine that is not a tag.
- Variety against last week in the wish box.
- Other constraints (diet labels, cuisine).
- A model's explanations.
- Leftovers across weeks or checked against yields: leftovers by hand are checked for order only, and the source's scale is offered, not checked.
- Leftovers of a meal already planned.
- Renaming something else, adding it or leftovers that name no meal over MCP, and naming the meal of leftovers after they are added ([ADR 0692](../../decisions/0692-leftovers-and-something-else.md)).
- Live updates.
- Taking the pantry's amounts off a week's list: a food on hand leaves its whole line out, see [pantry fit](3-2-pantry-fit.md).
