# 0127: MCP get_planning_context

Date: 2026-12-18. Status: accepted.

## Context

Issue 437, part of epic 21 and Phase 2 item 4 of the [roadmap](../plans/08-roadmap.md). [ADR 0063](0063-mcp-week-plan-tools.md) gave an assistant `propose_week_plan` and `commit_week_plan`, and [ADR 0076](0076-the-week-solver.md) and [ADR 0083](0083-pantry-first-suggestions.md) left `get_planning_context` for later. To plan a week in chat the assistant has to dig eater ids out of `get_week_plan` and cannot see verdicts, how long ago a recipe was cooked or the pantry at all, which the app's planner weighs. Out of scope: stored night constraints or a calendar of outside events (the app keeps none), pantry amounts, verdict notes, recipes never cooked (`search_recipes` finds them), `insufficient_scope` step-up, connection permissions, the pantry tools, and any model call.

## Decision

1. **`get_planning_context`** is read-only and listed for every token and connection, with no permission. Hints: read-only, not destructive, idempotent, not open world. The input is `date`, any date in the week, read and refused as `get_week_plan` does (omitted: the server's UTC week; text that is not `yyyy-MM-dd`: the date message; outside 1900 to 2999: the existing refusal).
2. **The query** is `GetPlanningContext(Caller, Monday, Today)`, handled in `PlanningHandlers`. The handler gathers with the helpers `ProposeWeek` uses: the roster, the recipe listings, `ListLastCookedAsync`, `ListRecentVerdictsAsync`, the pantry and `ListTagsAsync`. It saves nothing and asks no model.
3. **The choosing** is one pure Domain function, `PlanningContextRules.From`, which orders and caps; the handler holds no rule. Eaters by name, with their ids, whether they are a member, their diets and the foods they do not eat (`allergy` or `avoids`). Recipes cooked at least once, newest last-cooked first (a tie by title, then id), at most 40, with `moreCooked` counting the rest; a recipe that is gone is left out; each carries each eater's newest verdict with its day and `refusedTwiceBy`. The pantry has one entry per food that is have or low somewhere (`PantryRules.OnHand`), `low` when no location has it as have and `useBy` the soonest date from today on (`PantryRules.UseByDates`); foods with a use-by come first, soonest first, then the rest by name, at most 100, with `morePantry`. Tags most used first, at most 50. `openDays` are the days from today on with no meal, `WeekProposer.EmptyDays`, the days `propose_week_plan` fills by default.
4. **Refused twice** is decided once: `ProposalVerdict.RefusedTwice`, lifted out of `NightRules.Faults`, which both it and the context call. `refusedTwiceBy` therefore always agrees with the nights `propose_week_plan` and `validate_plan` refuse.
5. **The answer** is structured content with a short text form, as the other planning tools give. Dates are `yyyy-MM-dd`; verdicts, food kinds and diets are lower-case words (diets joined with a hyphen, as `gluten-free`).

## How "AI proposes, people approve" and "no quantity arithmetic" are met

The tool only reads. It gives an assistant the facts the app's planner already uses so its own suggestions can be checked by `validate_plan` and committed only with the member's token permission, as before. It carries no amounts and does no arithmetic; the pantry says what is on hand, never how much.

## Costs accepted and limits

1. The answer shows the 40 most recently cooked recipes and says how many more there are; an assistant looking for an older or never-cooked recipe uses `search_recipes`. The same holds for 100 foods and 50 tags.
2. A use-by date before today is no date: the food is listed in its place among those without one, as the planner treats it.
3. Verdict notes are not given, since notes are free text a member wrote about a meal, not facts the planner weighs.
4. The answer holds the household's allergies and what people thought of meals, so a token that reads it shows them to its assistant; every read-only token already sees `get_week_plan`'s verdicts and food conflicts.
