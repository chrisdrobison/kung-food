# 0076: The week solver: night rules, a plan check and a search over the whole week, in the Domain

Date: 2026-12-14. Status: accepted.

## Context

Epic 19, Phase 2 item 2 of the [roadmap](../plans/08-roadmap.md), the "Filter, score, solve, explain" of [plan 05](../plans/05-ai-mcp-and-planning.md). Suggest meals ([ADR 0055](0055-suggest-meals-by-code.md)) picks day by day from verdicts, time since cooked and last week, and leaves out a recipe any eater does not eat ([ADR 0057](0057-foods-an-eater-does-not-eat.md)). ADR 0055 put off the solver "until there are constraints that need them". This record decides the whole shape so that five slices (issues 309 to 313) build one design. Each slice may add an addendum here when it changes a number or a rule; it does not write a second design.

What a recipe gives the planner today: its total time when it has one, its tags, and the catalogue foods of its lines with their category. What it does not give: a cuisine, equipment, a season. The pantry does not exist yet.

## Decision

1. **Three pure parts in `KungFood.Domain/Planning`, each used by more than one caller.**
   1. `NightRules`: the hard rules for one meal on one night (who eats, the time budget).
   2. `PlanCheck`: the night rules applied to meals someone else chose. It is `validate_plan`.
   3. `WeekSolver`: the pick of a whole week. It replaces the greedy pick of `WeekProposer`; the two do not live side by side.
   The filter of the proposer and the check of a committed plan are the same `NightRules`, so a plan made in chat obeys what a plan made in the app obeys.

2. **A night has inputs** (issue 309). Each day asked for carries the eaters of that night (default every current eater) and an optional time budget in whole minutes (default none). They are part of the request and are not stored: the week plan stores meals, and a meal already has its eaters ([ADR 0051](0051-week-plan-by-hand.md)). Accepting a proposal adds each meal with its night's eaters. This ends cost 7 of ADR 0057: a food one person does not eat removes a recipe only from the nights that person eats.

3. **Night rules.** For a recipe on a night, in this order:

   | Rule | Fault | In the proposer | In the plan check |
   |---|---|---|---|
   | A line's food is an allergy of an eater of that night | `Allergy` | never proposed | blocking |
   | A line's food is avoided by an eater of that night | `Avoided` | never proposed | warning |
   | The recipe's total time is over the night's budget | `OverTime` | never proposed | warning |
   | An eater of that night refused it at both of their two latest verdicts on it | `RefusedTwice` | never proposed | warning |

   A recipe with no total time passes a budget and loses 2 points on that night. One refusal is not a rule; it stays -8 points. The limits of ADR 0057 stand: only lines the catalogue recognises are checked, and no wording promises that a meal is safe.

4. **The plan check** (issue 310). `PlanCheck.Check(meals, facts)` answers, per meal, its faults with the eater and the food or the minutes. Only `Allergy` is blocking. `commit_week_plan` ([ADR 0063](0063-mcp-week-plan-tools.md)) and accepting a proposal refuse a plan with a blocking fault, all or nothing, naming each. A read-only MCP tool `validate_plan` gives the same answer and saves nothing. Adding or changing a meal by hand in the app is not refused: the person sees the warning of [ADR 0059](0059-food-warnings-on-the-week-plan.md) and decides. An assistant's plan is checked harder than a person's because a person approved nothing in it yet (hard rule 3).

5. **Night points.** The points of ADR 0055 stand, summed over the eaters of the night, not the household. Added: -2 for a recipe with no total time on a budgeted night.

6. **Week points** (issue 311), over the whole answer, locked meals and the week's existing recipe meals included:

   | Fact | Points |
   |---|---|
   | Two meals on following days share a protein group | -4 |
   | A protein group in a third or later meal of the week | -3 each |
   | Two meals of the week share a fresh food, each food once per pair, at most 3 per pair | +1 |

   A recipe's protein groups are the categories `Meat`, `Poultry`, `Seafood`, `Legume` and `Egg` among its matched lines; a recipe with none of them has no group and never loses variety points. Fresh foods are those in `Vegetable`, `Herb`, `Fruit` and `Dairy`. Integers only, in one file with the night points (`WeekProposalScoring`); these tables change with it.

7. **The search is ours, pure C#, in the Domain: a beam search.** Days in date order; for each day the 40 best recipes by night points that pass the night rules; a beam of the 200 best partial weeks by total points; a recipe at most once in a week. Ties break by title (ordinal, ignoring case), then id, at every step, so the same facts give the same answer, with no clock and no randomness. Alternates for a day are the next two recipes by total points with the rest of the week held fixed, and are not used up for other days. A week of 7 days is at most 7 x 200 x 40 scored steps.

8. **Reasons stay code.** `WeekProposalReasons` gains phrases for the new facts ("Ready in 25 minutes", "Uses the cilantro from Tuesday", "No fish yet this week"), still at most 3 per recipe, verdicts first, each true of the pick because it is made from the points that chose it.

9. **Lock, regenerate and leftovers** (issue 312). The request carries locked meals (day and recipe): the solver keeps them and counts them in the week points. The request carries a number of leftovers nights: the solver gives each to a day at least 1 and at most 3 days after a picked or locked recipe meal that has a yield, the source's scale is doubled, and accepting adds the leftovers meal after its source as [ADR 0053](0053-leftovers-in-the-week-plan.md) stores it. A proposal is still not stored; the sheet holds the locks.

10. **A model comes last and only explains** (issue 313). Free-text wishes become preferences the member sees and accepts before the solver uses them; a model writes one line per meal from the facts the solver used; any swap it suggests goes through `PlanCheck`. With no model or the cap spent, everything above works unchanged. It needs an evaluation on real calls, approved by the owner, before it is built.

11. **Transports.** The Suggest sheet on `/plan` and the MCP tools `propose_week_plan`, `validate_plan` and `commit_week_plan` send the same messages with the same inputs. `get_planning_context` waits for the pantry.

## Costs accepted

1. A beam search does not prove its answer is the best week. With 7 days and a beam of 200 the cases where it misses are narrow, and a miss is a slightly worse suggestion a person can swap, not a broken rule: the night rules are filters, never points.
2. The points are still a guess made without data. They are in one file.
3. Variety is by protein group only. Cuisine would need a fact recipes do not have; tags are free text and are not used.
4. Overlap counts foods, not amounts: two recipes that each need half a bunch of cilantro and two that need a sprig each score alike.
5. A recipe with no total time passes every time budget.
6. `RefusedTwice` reads two verdicts per eater and recipe where one was read; the query of ADR 0055 point 9 changes.
7. A hand-added meal with an allergy conflict is allowed, with its warning.

## Left for later

Pantry fit, use-by and the pantry-first dial (epic 25); equipment and season; breakfasts and lunches; cuisine; storing a draft proposal; `get_planning_context`; a provably best week.

## Not chosen

1. **OR-Tools CP-SAT**, which plan 05 named first with beam search as its fallback. It is a native library: it cannot be referenced from the Domain (hard rule 1), so the solver would be a port with an adapter in a data source, its native binaries would ship in the image for each platform, and the pure rules of the week could not be tested in the Specs tier by calling the Domain. The problem is 7 slots over at most a few hundred recipes with soft pairwise points, which a beam search answers in milliseconds. If the model grows constraints a search cannot hold (counts across weeks, budgets of money, a pantry to empty), the solver becomes a port then, and `NightRules`, `PlanCheck` and the points stay as they are.
2. **Keeping the greedy pick as a fallback.** Two pickers would need two sets of tests and could disagree.
3. **Refusing a hand-added meal with an allergy.** The person adding it may know something the catalogue does not; the app warns and they decide.
4. **A model choosing the meals.** It forgets constraints and repeats itself ([research 05](../research/05-integrations-ai.md)).
5. **Storing the night inputs on the week.** Nothing else reads them, and a stored draft would need cleaning up.

## Addendum: issue 309, the night inputs

1. **Request.** `WeekProposalRequest` keeps `days` and gains `nights`, a list of `{day, eaterIds?, budgetMinutes?}`. A day with no entry is for every current eater with no budget, so an old client is unchanged. A night's day must be one of the days asked for, named once (`proposal-days-invalid`). Eaters go through the rules of a planned meal's eaters (`planned-meal-eaters-invalid`). A budget is 5 to 600 minutes (`NightRules.MinBudget`, `MaxBudget`), refused with `proposal-budget-invalid`. The MCP tool `propose_week_plan` takes the same `nights`.
2. **Answer.** Each proposed day echoes its eaters (ids and names) and its budget, so accepting sends the night's eaters in each pick's `eaterIds` (a pick already carried them) and an assistant passes a day's eaters from `propose_week_plan` to `commit_week_plan`.
3. **`LeftOut`** counts recipes that, on every night asked for, have an allergy or avoided-food fault. A recipe kept from only some nights, or by time or refusals, is not counted, so "left out for foods someone does not eat" stays true of what it counts.
4. **Verdicts.** `ProposalVerdict` carries the eater's id, their latest verdict and the one before. `ICookLogRepository.ListLatestVerdictsAsync` became `ListRecentVerdictsAsync`: still one query, now each eater's two newest verdicts per recipe, newest first. A night's points and reasons use only the verdicts of its eaters. `RefusedTwice` needs both verdicts to be `Refused`.
5. **Time reason.** "Ready in 25 minutes" is given only on a budgeted night for a recipe with a time, and comes after the verdict reasons and before the recency reason, inside the limit of 3. A recipe with no time on a budgeted night has no such reason and the -2 of point 5.
6. **Faults shape.** `NightRules.Faults(eaters, budget, foods, totalMinutes, verdicts)` returns `NightFault`s (kind, eater, food, minutes and budget as they apply) in the order of point 3: allergies, then avoided foods (by food, then eater), then time, then refusals (by eater). `PlanCheck` will call it as it is.
7. **Sheet.** The Suggest sheet offers a time limit of Any, 30, 45 or 60 minutes per ticked day, and a name per eater to take off that day when the household has more than one eater; at least one stays.

## Addendum: issue 310, the plan check

1. **Where it runs.** In the `AcceptWeekProposal` handler, after every pick has become a meal and before the one update, so the app's Suggest sheet and `commit_week_plan` get it from one place. It checks each meal for the eaters of that meal with no time limit (accepting carries none), through `PlanCheck`, and only a blocking fault refuses. The facts are gathered by the helpers `ProposeWeek` uses (the recent verdicts; the matched foods, here of only the recipes named), not a copy.
2. **Refusal shape.** `ProposalPicksRefused` stays the one answer. Each meal with an allergy gets a refusal whose error is `PickHasAllergyConflict`, carrying the `CheckedMeal` (day, recipe, title, its faults), so every meal is named and the error types of ADR 0063 are unchanged. It is raised before the update and so alone: a day too full is not reported beside it. The HTTP edge maps it to `plan-has-allergy-conflict` (409, as `plan-day-full`) with `meals`, each `index`, `day`, `recipeId`, `title` and `conflicts` (`eaterId`, `eaterName`, `food`). `commit_week_plan` names each in its `refused` list, with the eater and the food.
3. **The query.** `CheckPlan(picks, day budgets)` takes picks as `commit_week_plan` takes them (day, recipe, optional eaters; scale and note are not read) and a minutes limit per day, 5 to 600 and named once (`proposal-budget-invalid`, `proposal-days-invalid`). It refuses what commit would for the picks (`proposal-picks-invalid`, `no-such-recipe`, `planned-meal-eaters-invalid`) and answers each meal in order with its faults, each marked blocking or a warning. It checks no week and no room on a day.
4. **`validate_plan`.** Input: `meals` as `commit_week_plan` takes them, without `date`, and optional `dayLimits` (`day`, `minutes`). Answer, in text and structured content: `wouldBeRefused`, and per meal its entry, day, recipe, title and faults (`kind` `allergy`, `avoided`, `over-time` or `refused-twice`, `blocking`, eater, food, minutes, `limitMinutes`, a sentence). A plan with no fault answers that none was found in the ingredient lines the catalogue recognises, and that this does not promise it is safe.
5. **Hand edits** stay unchecked, as point 4 says; a test pins it.
