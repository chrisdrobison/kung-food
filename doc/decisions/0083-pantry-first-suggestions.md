# 0083: Pantry first: Suggest meals can prefer recipes with little to buy, by night points that never outweigh a wish

Date: 2026-12-15. Status: accepted.

Added later: see [0091](0091-use-by-dates.md): with a pantry setting, use-by dates add week points for using food in time and make a food on hand only up to its last date. See [0090](0090-pantry-fit-on-recipes.md): `PantryFit` is now built on one rule shared with the recipe page, and a staple the pantry lists as out counts as to buy.

## Context

Issue 337, the last piece of epic 19 and part of the pantry work in epic 23. The week solver ([ADR 0076](0076-the-week-solver.md)) left "the pantry-first dial" for when the pantry existed, which it now does ([ADR 0079](0079-pantry-by-hand.md)). Preferences for the week ([ADR 0077](0077-preferences-for-the-week.md)) set the shape: a soft signal is points in the one table, never a filter, and a wish wins.

## Decision

1. **A setting with three values**, `PantryFirst` in the Domain: `Off` (the default), `Some` and `Most`. It is part of the request (`ProposeWeek.PantryFirst`), not stored. An absent value is `Off`, and then the answer is exactly what it was and the pantry is not read.
2. **Facts.** When the setting is not `Off` the handler reads the household's pantry through `IPantryRepository` and gives the Domain the catalogue food ids on hand (`PantryRules.OnHand`: have or low in at least one location; out everywhere, or not listed, is not on hand) and, for each recipe, how many of its lines the catalogue does not know (counted from the ingredient lines `ProposeWeek` already reads, so no query is widened). The planning rules take that set and those counts, never the pantry. Exact amounts are ignored.
3. **What counts as to buy for a recipe** (`PantryFit`): its distinct catalogue foods, less the categories spice, oil or fat and baking staple (people seldom list them), less the foods on hand; plus one for each line the catalogue does not know. The model has no optional marker on a line, so none is left out for that.
4. **Points** (night points, in `WeekProposalScoring`, so they also decide which 40 recipes per night enter the beam, the alternates and the days beside kept meals):

| Setting | Points | Counted at most |
|---|---|---|
| `Off` | 0 | |
| `Some` | -1 for each thing to buy | 6 |
| `Most` | -3 for each thing to buy | 8 |

   The most a recipe can lose is 24, under `PreferencePoints` (100), so a wish still wins. The points never touch `NightRules` or `PlanCheck`: an allergy, an avoided food, a time limit and a refusal still decide what a night may have.
5. **Reasons** (`WeekProposalReasons`, placed after an asked-for wish and before the verdicts, at most 3 in all, only when the setting is not `Off`): "Pantry has the main foods" when nothing is to buy and the recipe has at least one counted food; "Pantry has all but leek" or "Pantry has all but leek and rice" when one or two recognised foods are to buy, no unrecognised line is, and at least one counted food is on hand. Otherwise no phrase, so the phrase is always true of the pick.
6. **Transports.** `WeekProposalRequest.pantryFirst` (`off`, `some`, `most`, absent is `off`; another value is refused as the contract refuses any enum) and the `pantryFirst` argument of the MCP tool `propose_week_plan` (the same three words; another is a tool error). Both say it is a preference, not a rule. `validate_plan` and `commit_week_plan` do not change.
7. **The Suggest sheet** has one select, "Pantry", with "Shop freely", "Use the pantry" and "Avoid the store", beside the leftovers nights. It is offered only when the pantry has a food on hand; the pantry is read after the sheet opens, and if that fails the control is simply not offered. The choice is sent with every ask, "Suggest others" included.

## Costs accepted

1. The three categories are a guess at what people do not list. A household that does list salt will see it never count.
2. Amounts are ignored: a pinch of rice counts as rice.
3. A food two meals share is counted in each, so buying it once for two meals is not rewarded.
4. A line the catalogue does not know counts as one thing to buy, though it may be in the house (water, a brand name), and a recipe with such a line never gets a pantry phrase. Recipes with many such lines lose up to the cap.
5. A food that is low counts as on hand.

## Not built

Use-by dates, substitutes, taking the pantry off the shopping list, `get_planning_context` (added later: see [ADR 0127](0127-mcp-planning-context.md)), remembering the setting, and any measure of how the setting feels on a real household's week.

## Not chosen

1. **A filter on recipes the pantry cannot make.** It could empty a night, and a household that wants the store sometimes would have no way to say so.
2. **Reading the pantry always.** The default answer must stay as it was, and a household that never uses the setting should not pay for the read.
3. **Pantry points outside the night points.** Then a food-heavy week could be chosen whole against the recipes that entered the beam, and the alternates would not follow the setting.

Added later: see [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md). The select is in the Suggest panel.
