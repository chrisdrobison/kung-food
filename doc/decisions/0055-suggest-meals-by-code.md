# 0055: Suggest meals by code

Date: 2026-12-11. Status: accepted.

## Context

Issue 215, the first slice of the planner in [plan 05](../plans/05-ai-mcp-and-planning.md). The week plan is filled by hand ([ADR 0051](0051-week-plan-by-hand.md)) and the cook log holds each eater's verdicts and the dates a recipe was cooked ([ADR 0045](0045-cook-log.md), [0054](0054-how-did-it-go.md)). This slice uses them to suggest a recipe for each empty day: filter, score and pick, by code only. No model is called, no solver library is added and nothing is saved until the member accepts. Out of scope: everything in "Left for later".

## Decision

1. **Code now, a solver and a model later.** The filter, the points and a greedy pick are enough while the only facts are verdicts, time since cooked and what the week holds. A constraint solver (CP-SAT) and a model's one-line explanations wait until there are constraints that need them: dietary flags, time per night, variety, ingredient overlap. Until then the reasons are made by code from the same facts the points use, so they are always true of the pick.
2. **The pure rules are in the Domain.** `WeekProposer.Propose` takes `WeekProposalFacts` (the household's recipes, each current eater's latest verdict per recipe, each recipe's last cooked date, the recipes planned this week and the week before, the days, the caller's today and the recipes to leave out) and returns a `WeekProposal`. It reads no clock and uses no randomness. `PlanningHandlers` gathers the facts (one read each of the two weeks, the recipe list, `ListLastCookedAsync` and the new `ListLatestVerdictsAsync`) and calls it.
3. **Filter.** A recipe is never proposed when it is planned in the week asked about (any day), when it is in `without`, or when the same answer already uses it as a pick or an alternate for another day. A recipe appears at most once in an answer.
4. **Points** (`WeekProposalScoring`, integers only, written here as they are in the code):

   | Fact | Points |
   |---|---|
   | Each eater's latest verdict: Loved | +3 |
   | Liked | +2 |
   | Tolerated | 0 |
   | Refused | -8 |
   | Never cooked | +2 |
   | Last cooked 14 days or fewer before the proposed day | -6 |
   | 15 to 28 days before | 0 |
   | 29 to 56 days before | +2 |
   | More than 56 days before | +4 |
   | Planned in the week before | -4 |

   The verdict points are summed over the household's current eaters; (Added later: see [ADR 0076](0076-the-week-solver.md), which sums them over the eaters of the night.) an eater who has left, and a verdict from an earlier entry, count for nothing. The days since cooked are counted to the day proposed, so the same recipe can score differently on different days. A date cooked after the proposed day counts as within 14 days.
5. **Pick and tie-break.** Days are taken in date order whatever order they were asked in. Each takes the highest-scoring recipe left and the next two as alternates, and all three are used up for later days. Equal points break by title (ordinal, ignoring case), then by id, so the same facts always give the same answer. A day with no recipe left has no pick and no alternates. (Added later: see [ADR 0076](0076-the-week-solver.md), whose addendum for issue 311 picks the whole week at once and breaks ties by a hash of the recipe id and the week's Monday, not by title.)
6. **Reasons** (`WeekProposalReasons`, the only place the wording is written, returned by the API as strings, at most 3 per recipe, in this order of facts): verdicts first, one phrase per verdict in the order Loved, Liked, Refused, naming the eaters in name order ("Ada loved it", "Ada and Sam loved it", "Ada, Robin and Sam loved it", and "4 people loved it" for more than three; Tolerated gives none); then time since cooked ("Never cooked", "Cooked today", "Cooked yesterday", "Cooked 5 days ago" up to 14 days, "Not cooked for 6 weeks" from 29 days, nothing between), counted to the caller's today; then "Planned last week". Three verdict groups leave no room for the rest.
7. **The proposal is not stored.** `POST /api/households/{h}/week-plans/{monday}/proposal` takes `{days, today, without?}` and answers `{days: [{day, pick, alternates}]}`. It is a POST only because of its body and changes nothing. The caller's own date comes in as `today`, as in ADR 0051, and days before it are refused. `without` is the way to ask for others: the sheet sends every recipe it has shown so far, picks and alternates, and keeps the last 100. A longer list is refused.
8. **Accept is a plain batch add.** `POST .../proposal/accepted` takes `{picks: [{day, recipeId}]}` and adds each as an ordinary recipe meal (scale 1, every eater, no note) at the end of its day, in one `IWeekPlanRepository.UpdateAsync`: all or none. It does not check that the picks came from a proposal, or that the recipe is not already planned. It refuses a day outside the week (`planned-place-invalid`), a recipe the household lacks (`no-such-recipe`), a day that would pass 12 meals (`plan-day-full`), and no picks, more than 100, or a recipe twice (`proposal-picks-invalid`). Two meals of one day are allowed; the sheet only ever sends one per day.
9. **Facts from the cook log in one query.** `ICookLogRepository.ListLatestVerdictsAsync(householdId)` gives each eater's newest verdict on each recipe (newest by date cooked, then when it was recorded, then entry id, as `CookLogRules.Summarise` does) in one query over entries and verdicts. The Postgres adapter reads the joined rows and keeps the newest of each recipe and eater in code. No migration. (Added later: see [ADR 0076](0076-the-week-solver.md), which keeps the two newest.)
10. **The web app.** "Suggest meals" on `/plan`, beside the shopping button and off when offline or when no day of the week is today or later, opens a sheet (`PlanSuggestDialog.vue`) listing today's and later days, ticked when empty. Suggest shows a pick per day with its reasons and up to two alternates with Use this, a way to leave a day out, Suggest others, and Add to the plan. Errors from either call show in the sheet.

## Costs accepted

1. The points are a guess made without data. They are in one file so they can be tuned; the table above must change with them.
2. Greedy, day by day: an early day takes the best recipes whatever the later ones would have liked. Variety and overlap need the solver.
3. Verdicts of an eater who has left the household stop counting.
4. A recipe that is a favourite but was cooked within two weeks of the day scores -3 for one eater who loved it, so a never-cooked recipe wins. That is the intent.
5. Reasons are phrases from a fixed list, not prose. "Cooked 5 days ago" counts to the caller's today while the points count to the proposed day, so they can differ for a day far ahead.
6. Suggest others remembers only the last 100 recipes shown, so a very large household can see an early one again.
7. Accept can add a recipe the week already has, since it is a plain add.

## Left for later

Dietary flags and allergens, time per night, variety by cuisine or protein, ingredient overlap and use-by, leftovers proposed with the plan, lock and regenerate, a constraint solver, a model's explanations and alternates, pantry fit, the MCP tools, and who eats each night (every proposed meal is for everyone).

## Not chosen

1. **A solver library now.** It would add a dependency for constraints that do not exist yet.
2. **A model for the pick.** It forgets constraints and repeats itself; plan 05 keeps it for explaining.
3. **Storing the proposal.** Nothing is saved before Accept (rule 3 in spirit); Suggest others and a swap would otherwise need a draft to clean up.
4. **Accept re-running the proposer.** The member's swaps and drops would be lost, and the same facts could answer differently a moment later.

Added later: see [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md). The suggest sheet is a side panel that asks at once and adds one dish at a time.
