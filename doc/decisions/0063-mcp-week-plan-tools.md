# 0063: MCP week plan tools

Date: 2026-12-12. Status: accepted.

## Context

Issue 231, Phase 2 item 4 of the [roadmap](../plans/08-roadmap.md). [ADR 0061](0061-mcp-server-with-access-tokens.md) gave a member's assistant four read-only tools and [ADR 0062](0062-mcp-shopping-list-changes.md) one tool that changes the shopping list, behind a permission on the token. "Plan my week" is the next thing people ask. The app already proposes meals by code ([ADR 0055](0055-suggest-meals-by-code.md)) and adds the accepted picks as ordinary meals in one change ([ADR 0051](0051-week-plan-by-hand.md)). Out of scope: OAuth, `validate_plan` and `get_planning_context` as tools, moving or removing meals, leftovers and eating out through MCP, `log_cook`, and any model call.

## Decision

1. **A token's permissions are a set.** `AccessTokenPermissions` gains `ChangeWeekPlan` (2) beside `ChangeShoppingList` (1); `ReadOnly` (0) is the empty set. The column is the same integer, so no migration is needed and every token keeps its value (0, 1 stay as they are). The API takes and returns `permissions`, a list of names (`[]`, `["ChangeShoppingList"]`, `["ChangeShoppingList","ChangeWeekPlan"]`), in place of the single `permission`; the web app is the only client and the old field is gone. An unknown, `ReadOnly` or repeated name is `access-token-permission-invalid` (400).
2. **`propose_week_plan` reads and saves nothing.** It is listed for every token, hinted read-only. Input: `date` (any day of the week; the current week by the server's UTC date when left out) and `days` (dates of that week; every day from today on that holds no meal when left out, as "Suggest meals" ticks them). It sends the existing `ProposeWeek` query, whose `Days` may now be null for "every empty day from today on" (`WeekProposer.EmptyDays`, so the rule lives in the domain). The answer gives, per day, the pick with its recipe id and title, up to two alternates, their short reasons, how many recipes were left out for foods someone does not eat, and the sentence that only recognised ingredient lines are checked. The description says the picks come from the app's planner (verdicts, time since cooked, last week) and that the assistant may put its own choices into `commit_week_plan`.
3. **`commit_week_plan` only adds.** It needs `ChangeWeekPlan` through the same policy, handler and `AddAuthorizationFilters()` as `update_shopping_list`, so a token without it is not shown the tool and is refused if it calls it, and a token with only this permission does not see `update_shopping_list`. Input: `date` and 1 to 21 `meals`, each a `day`, a `recipeId`, and optionally `scale` (an exact fraction or decimal, parsed by the Kitchen's `IngredientLineParser.ParseAmount` in the interactor), `eaterIds` and `note`. It sends the existing `AcceptWeekProposal` command, extended so a pick may carry a scale, eaters and a note (the app's own callers leave them out and get scale 1, everyone, no note) and a caller may lower the limit on picks (the app allows 100, the tool 21). Hints: not read-only, not destructive, not idempotent, not open-world.
4. **All or nothing, each refusal named.** The handler checks every pick (day in the week, recipe in this household, scale, note length, eaters, room on the day) and answers `ProposalPicksRefused`, a list of the entry number and the error for each pick that cannot be added; the day check against the stored plan runs inside the one `IWeekPlanRepository.UpdateAsync`, so nothing is saved when any fails. Each refusal is also a reason of the error, and the HTTP API maps the first, so its answers do not change. The tool answers `added: false` and names each refused entry with a sentence. An entry the tool cannot read (a day that is not `yyyy-MM-dd`, an id that is not an id) is named the same way before anything is sent. On success it answers what was added and the week as `get_week_plan` gives it, with each meal's food conflicts; a conflict is shown and never blocks.
5. **Eater ids.** `get_week_plan` now also lists the household's eaters with their ids (`eaterRefs`), because `eaterIds` has nothing to take otherwise.
6. **The web app.** Under "Connect Claude" the radio group becomes a named group ("What the token may do"): "Read only" always on and two checkboxes, "Change the shopping list" and "Change the meal plan", both off. The note and the warning say what the chosen set can do, and for the plan that it can add meals and cannot move or remove them; each token row lists its permissions in words. The group is a new `ui/AppCheckboxGroup.vue` and `ui/AppRadioGroup.vue`, now unused, is removed. The server instructions string names `commit_week_plan`.

## Why add-only

Moving and removing meals can lose someone's plan and the notes on it, and a model that sends the wrong day does so quietly. Adding is the one change a person fixes by looking at `/plan` and pressing remove. Hence no `confirm` flag as for shopping removals, and a destructive hint of false. Moving, removing, leftovers and eating out can each be a later tool with its own thought.

## Why a permission set

Planning and shopping are different trust. A member may want an assistant to add meals and not to touch the list, or the reverse. A flags enum makes each a permission that is checked alone and a later one a new flag with no rewrite. A token's permissions still cannot change after it is made.

## How "AI proposes, people approve" is met

[Hard rule 3](../../CLAUDE.md) says AI output is saved only as a Proposal the user accepts. Here the member's own assistant, not a model Kung Food calls, acts with a token that the member chose to give this permission, one by one, on `/account`; the picks that the app proposes come from code. The approval is the member's: the permission they ticked, and the confirmation that the assistant's client (Claude Code, for one) asks for before it runs a tool that changes data, which the not-read-only hint lets it do. That is not an approval of each meal in Kung Food: the server cannot tell that a person read the plan the assistant sends, and a client or a setting that runs tools without asking turns the check off. The tool's description tells the model to add only what the person agreed to. What the permission buys is that the change is small, additive and visible on `/plan` at once.

## Costs accepted

1. A token with `ChangeWeekPlan` can add up to 21 meals per call, as many calls as it likes, to any week, and fill a day to its limit of 12. The meals are ordinary and can be removed on `/plan`.
2. A recipe may be named once per call (the app's own rule for accepted picks); the tool refuses the call and says so, but does not name entries for this. Two meals of one recipe need two calls.
3. An entry the tool cannot read is named before the others are checked, so a call with both kinds of mistake needs two rounds to see them all.
4. The food check is the app's: only the ingredient lines the catalogue recognises, and a conflict is a warning.
5. `propose_week_plan` takes "today" from the server's UTC date, as `get_week_plan` takes the current week; near midnight for a household far from UTC a day may be offered that has passed. A person can name `days`.
6. A refused call from a token without the permission is a protocol error, not a tool error ([0062](0062-mcp-shopping-list-changes.md)).
