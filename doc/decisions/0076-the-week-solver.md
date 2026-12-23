# 0076: The week solver: night rules, a plan check and a search over the whole week, in the Domain

Date: 2026-12-14. Status: accepted.

## Context

Epic 19, Phase 2 item 2 of the [roadmap](../plans/08-roadmap.md), the "Filter, score, solve, explain" of [plan 05](../plans/05-ai-mcp-and-planning.md). Suggest meals ([ADR 0055](0055-suggest-meals-by-code.md)) picks day by day from verdicts, time since cooked and last week, and leaves out a recipe any eater does not eat ([ADR 0057](0057-foods-an-eater-does-not-eat.md)). ADR 0055 put off the solver "until there are constraints that need them". This record decides the whole shape so that five slices (issues 309 to 313) build one design. Each slice may add an addendum here when it changes a number or a rule; it does not write a second design.

What a recipe gives the planner today: its total time when it has one, its tags, and the catalogue foods of its lines with their category. What it does not give: a cuisine, equipment, a season. The pantry does not exist yet. Added later: see [ADR 0083](0083-pantry-first-suggestions.md).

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

   A recipe with no total time passes a budget and loses 2 points on that night. One refusal is not a rule; it stays -8 points. Only lines the catalogue recognises are checked (ADR 0057).

4. **The plan check** (issue 310). `PlanCheck.Check(meals, facts)` answers, per meal, its faults with the eater and the food or the minutes. Only `Allergy` is blocking. `commit_week_plan` ([ADR 0063](0063-mcp-week-plan-tools.md)) and accepting a proposal refuse a plan with a blocking fault, all or nothing, naming each. A read-only MCP tool `validate_plan` gives the same answer and saves nothing. Adding or changing a meal by hand in the app is not refused: the person sees the warning of [ADR 0059](0059-food-warnings-on-the-week-plan.md) and decides. An assistant's plan is checked harder than a person's because a person approved nothing in it yet (hard rule 3).

5. **Night points.** The points of ADR 0055 stand, summed over the eaters of the night, not the household. Added: -2 for a recipe with no total time on a budgeted night.

6. **Week points** (issue 311), over the whole answer, locked meals and the week's existing recipe meals included:

   | Fact | Points |
   |---|---|
   | Two meals on following days share a protein group | -4 |
   | A protein group in a third or later meal of the week | -3 each |
   | Two meals of the week share a fresh food, each food once per pair, at most 3 per pair | +1 |

   A recipe's protein groups are the categories `Meat`, `Poultry`, `Seafood`, `Legume` and `Egg` among its matched lines; a recipe with none of them has no group and never loses variety points. Fresh foods are those in `Vegetable`, `Herb`, `Fruit` and `Dairy`. Integers only, in one file with the night points (`WeekProposalScoring`); these tables change with it.

7. **The search is ours, pure C#, in the Domain: a beam search.** Days in date order; for each day the 40 best recipes by night points that pass the night rules; a beam of the 200 best partial weeks by total points; a recipe at most once in a week. Ties break by title (ordinal, ignoring case), then id, at every step, so the same facts give the same answer, with no clock and no randomness. (Added later: see the addendum for issue 311; ties break by a hash of the recipe id and the week's Monday, then id.) Alternates for a day are the next two recipes by total points with the rest of the week held fixed, and are not used up for other days. A week of 7 days is at most 7 x 200 x 40 scored steps.

8. **Reasons stay code.** `WeekProposalReasons` gains phrases for the new facts ("Ready in 25 minutes", "Uses the cilantro from Tuesday", "No fish yet this week"), still at most 3 per recipe, verdicts first, each true of the pick because it is made from the points that chose it.

9. **Lock, regenerate and leftovers** (issue 312). The request carries locked meals (day and recipe): the solver keeps them and counts them in the week points. The request carries a number of leftovers nights: the solver gives each to a day at least 1 and at most 3 days after a picked or locked recipe meal that has a yield, the source's scale is doubled, and accepting adds the leftovers meal after its source as [ADR 0053](0053-leftovers-in-the-week-plan.md) stores it. A proposal is still not stored; the sheet holds the locks.

10. **A model comes last and only explains** (issue 313). Free-text wishes become preferences the member sees and accepts before the solver uses them; a model writes one line per meal from the facts the solver used; any swap it suggests goes through `PlanCheck`. With no model or the cap spent, everything above works unchanged. It needs an evaluation on real calls, approved by the owner, before it is built. (Added later: see the addendum for issues 321 and 313; no model writes the lines.)

11. **Transports.** The Suggest sheet on `/plan` and the MCP tools `propose_week_plan`, `validate_plan` and `commit_week_plan` send the same messages with the same inputs. `get_planning_context` waits for the pantry. Added later: `propose_week_plan` also takes the pantry setting of [ADR 0083](0083-pantry-first-suggestions.md); `get_planning_context` still waits. Added later still: `get_planning_context` is built, see [ADR 0127](0127-mcp-planning-context.md).

## Costs accepted

1. A beam search does not prove its answer is the best week. With 7 days and a beam of 200 the cases where it misses are narrow, and a miss is a slightly worse suggestion a person can swap, not a broken rule: the night rules are filters, never points.
2. The points are still a guess made without data. They are in one file.
3. Variety is by protein group only. Cuisine would need a fact recipes do not have; tags are free text and are not used.
4. Overlap counts foods, not amounts: two recipes that each need half a bunch of cilantro and two that need a sprig each score alike.
5. A recipe with no total time passes every time budget.
6. `RefusedTwice` reads two verdicts per eater and recipe where one was read; the query of ADR 0055 point 9 changes.
7. A hand-added meal with an allergy conflict is allowed, with its warning.

## Left for later

Pantry fit, use-by and the pantry-first dial (epic 25; added later: the dial is built, see [ADR 0083](0083-pantry-first-suggestions.md), and use-by dates, see [ADR 0091](0091-use-by-dates.md)); equipment and season; breakfasts and lunches; cuisine; storing a draft proposal; `get_planning_context` (added later: see [ADR 0127](0127-mcp-planning-context.md)); a provably best week.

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

## Addendum: issue 311, the week search

1. **Built.** `WeekSolver` (Domain) is the beam search of point 7; `WeekProposer.Propose` is still the one public entry and calls it. The proposer filters with `NightRules.Faults` and scores a night with the night points as before, then hands the solver each night's candidates. The week points are `WeekProposalScoring.ForJoining`, with their constants and the protein and fresh category sets in that file; a recipe's groups and fresh foods are a `MealProfile` made from its matched lines. The greedy pick is gone.
2. **Tie-break (changes point 7 and [ADR 0055](0055-suggest-meals-by-code.md) point 5).** Equal points break by `WeekTieBreak.Key(recipeId, monday)`, smaller first, then by id, in the cut to the 40 best per night, in ordering partial weeks and in the alternates. The key is FNV-1a 64 over the Monday's day number (4 bytes, little-endian) then the recipe id (16 bytes in the order of its text): fixed arithmetic, the same on every machine, never `GetHashCode`, a clock or randomness. The same facts and week give the same answer; another week draws from another part of the library, where thousands of never-cooked recipes would otherwise all start at the top of the alphabet. Titles no longer matter to any order. The Monday is a new field of `WeekProposalFacts`.
3. **Planned meals count.** Point 6 says the week's existing recipe meals are in the week points, so each planned recipe meal (kind recipe, on its day) is a `PlacedMeal` the nights are scored against: a chicken meal planned for Tuesday costs a chicken pick on Wednesday 4 points. A planned recipe is still never proposed. Leftovers and eating out carry no groups and are not counted. `WeekProposalFacts.PlannedThisWeek` is therefore a list of day and recipe, not a set of ids.
4. **Week points, as built.** Following days means a difference of exactly one day, and a pair costs 4 once however many groups it shares. The third-meal penalty is 3 for each meal beyond the second in a group, for each group, whatever the order they were added in. The fresh bonus is the number of fresh food ids two meals share, at most 3, for every pair of meals in the week on any days. Fresh foods count by catalogue food, so "basil" and "Thai basil" are two foods.
5. **A night with no recipe.** A night is left empty only when none of its 40 candidates is still free; the search never skips a night to avoid points.
6. **Alternates (changes point 7's wording, as 0076 already did for 0055).** For a night, the alternates are the two best other candidates of that night's 40 by night points plus the week points they would earn against the rest of the chosen week with this night's pick taken out, ties by the key. A recipe picked for any night of the week is never an alternate. An alternate may be offered on two nights, as point 7 says they are not used up; "Suggest others" still sends everything shown back as `without`.
7. **Reasons.** `WeekProposalReasons` gains two phrases, made from the chosen week and so true of it: "Shares basil and spinach with Tuesday" (the fresh foods, at most 3 and in name order, that the pick shares with the one other meal of the week it shares most with, earliest day on a tie; a planned meal counts) and "No poultry yet this week" (a protein group of the pick, the first by category order, that no other meal of the week has; wording meat, poultry, seafood, legumes, eggs). They come after the verdicts and the time and before how long since cooked, inside the limit of 3, so a night with three verdict groups shows none of them. No phrase is given for a variety penalty: a pick is never described by what it is not.
8. **Facts.** The proposal always reads every recipe's ingredient lines and matches them to the catalogue, where it read them only when an eater kept a food. It is the same single `ListIngredientLinesAsync` read; the cost is measured in the pull request for issue 311.

## Addendum: issue 312, locks and leftovers

1. **Kept picks.** `WeekProposalFacts.Locked` is a list of day and recipe. The solver gets that night as a `SolverNight` with its one candidate and `Locked`: it is never leftovers, has no alternates, counts for week points like a planned meal, and its recipe is no candidate for any other night, nor left out by `without` (the sheet sends everything shown, kept picks included, as `without`). Request: `locked` on `WeekProposalRequest` and the MCP tool `propose_week_plan`; each day is one of the days asked for, named once (`proposal-days-invalid`), each recipe once and not already planned that week (`proposal-picks-invalid`, `recipe-repeated`), and in the household (`no-such-recipe`).
2. **A kept pick with a fault is refused.** The handler runs `PlanCheck` over the kept picks, for the eaters and the limit of their night as asked now, and refuses the whole proposal with `locked-pick-breaks-night-rules` (409) if any has any fault, warnings too, since the proposer would never have proposed it. The answer names each meal with its faults. Nothing is changed and no other night is solved.
3. **Leftovers nights are chosen by the solver, from a count (point 9).** `leftoversNights` is 0 to one fewer than the days asked for (`proposal-leftovers-invalid`). In the beam each night that is not kept may be leftovers of the earliest pick before it that is one to three days earlier and that no other leftovers night is of; earliest, so that nearer picks stay free for later nights. A leftovers night earns no points and adds nothing to the week's variety. Each count of leftovers nights keeps its own beam, so a leftovers night is not cut for earning less than a recipe. The answer has as many as fit, and fewer when too few picks are in reach. A planned meal of the week is not a source: only a pick or a kept pick, so that the source's scale can be raised in the same accept.
4. **Scale.** The source comes back with `scale` 2 (a whole number; a yield is not read, so any recipe can be a source) and the leftovers day with `leftovers` (source day, recipe id, title) and no pick. Accepting sends the source with `scale` 2 and the leftovers as a pick with `leftovers` true and the recipe of the meal they are of, so the proposal's answer is what the sheet and an assistant send back; `ProposalPickRequest` gains `leftovers` and `scale`, and the MCP entry `leftovers`.
5. **Accepting leftovers.** In the same update as the recipe meals, after them: leftovers of the latest recipe meal of that recipe on or before their day, in the week or just added (`no-such-planned-meal` when the week holds none, `leftovers-before-source` when it holds it only later). The leftovers keep their own eaters and a pick's note is read as for any meal. A leftovers pick is not a second meal of the recipe for the rule that a recipe is added once (`WeekProposer.ProblemWithPicks` takes the count of leftovers separately). The plan check of ADR 0076 point 4 runs on every pick, a leftovers pick as the recipe it is of with its own eaters, so an eater allergic to a food in the source's recipe refuses the leftovers, and all.
6. **Suggest others.** The sheet sends the kept picks as `locked`, everything shown as `without`, and the number of leftovers nights it shows as `leftoversNights`; "Leave out" on a meal also leaves out its leftovers and "Use this" on one moves its leftovers to the new recipe. Nothing is stored: kept picks live in the sheet.
7. **`validate_plan`** takes `leftovers` on a meal as `commit_week_plan` does and checks it as the recipe it is of.

Costs: the leftovers source is the earliest within reach, so a leftovers night can come three days after its meal when a nearer one was free; a person cannot ask for a given night to be leftovers; and a kept pick refused for a warning-only fault may surprise someone who changed a night's eaters.

## Addendum: issues 321 and 313, what was measured

1. **The beam search stays (issue 321, closed).** Measured against OR-Tools CP-SAT on invented libraries of 30 to 3,000 recipes ([research 11](../research/11-beam-search-versus-cp-sat.md)): the beam search found the best week among its 40 candidates per night in 405 of 416 proven cases, in 17 to 280 ms against a median of 0.5 to 5 s, and CP-SAT over every candidate proved nothing from 100 recipes up. The points the beam search leaves are in the cut to 40 per night, which it can widen itself.
2. **A model reads wishes and writes no lines (issue 313, changes point 10).** Measured on real calls ([research 12](../research/12-planner-wishes-and-explanations-evaluation.md)): wishes became the expected preferences in 90 of 104 cases, with every refusal case refused and the misses mild, so wishes are built, shown to the member before they apply and checked by code. The one-line explanations restated the code's reasons at greater length and drifted from them in wording, so the reasons stay code (point 8) and no model writes them.
3. **The programs that measured are not kept**; their results are, in the two research files.

Added later: see [0175](0175-the-week-plan-has-a-shelf-and-a-panel.md). The web app no longer offers Keep or Leave out and sends no `locked`; eaters and the time limit are for all the chosen days.
