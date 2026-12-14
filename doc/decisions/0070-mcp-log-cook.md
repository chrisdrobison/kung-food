# 0070: MCP log_cook

Date: 2026-12-14. Status: accepted.

## Context

Issue 292, Phase 2 item 4 of the [roadmap](../plans/08-roadmap.md). [ADR 0061](0061-mcp-server-with-access-tokens.md) gave a member's assistant read tools, [0062](0062-mcp-shopping-list-changes.md), [0063](0063-mcp-week-plan-tools.md) and [0064](0064-mcp-save-recipe.md) tools that change the shopping list, the meal plan and recipes, each behind a permission on the token. The next thing people say to an assistant is "we made the chili last night, everyone loved it", and the cook log ([ADR 0045](0045-cook-log.md)) is what the planner reads ([ADR 0055](0055-suggest-meals-by-code.md)). Out of scope: changing or deleting a log entry, answering a planned meal (`plannedMeal`), recording more than one recipe per call, and any model call by Kung Food.

## Decision

1. **A fourth permission, `ChangeCookLog` (8), shown on `/account` as "Log what you cook".** The column is the same integer with no check constraint on its values, so the flag needs no migration, and no existing token has it. The API names it `ChangeCookLog`. The checkbox's words follow the others: a few words beside the box ("Add cook log entries, not change them"), the longer account in the info popover, and "Can log cooks" in a token's row.
2. **`log_cook`** is listed only for a token with the permission and requires it by the same `[Authorize(Policy = ...)]` mechanism as the others (`McpAccessPolicy.ChangeCookLog`); a call without it is the protocol error of [0062](0062-mcp-shopping-list-changes.md). Hints: not read-only, not destructive, not idempotent, closed world. Input: `recipeId`, and optionally `date`, `scale`, `note` and `verdicts` (`{ eaterId, verdict, note? }`, `verdict` one of `Loved`, `Liked`, `Tolerated`, `Refused`).
3. **It sends the cook log's own command.** The tool sends the existing `RecordCookLogEntry` through the bus with the caller the token resolved to and no planned meal, so every rule of [0045](0045-cook-log.md) applies unchanged and is not repeated in the tool or its tests: the recipe must be in the household, the date, the scale, the note limits and the eaters of the verdicts are the app's. No domain rule is added. Each call adds one entry; a call repeated adds a second, and the description says so.
4. **Date.** `yyyy-MM-dd`, the person's own calendar date, which the cook log accepts from 1900-01-01 to one day after the server's UTC date. Left out, it is the server's UTC date, as `get_week_plan` and `propose_week_plan` default theirs. A date the handler refuses is named as "more than a day after the server's date" or "before 1900".
5. **Scale.** The exact form `get_recipe` and `commit_week_plan` take: a fraction or decimal such as `1/2`, `3/2` or `1.5`, read by `CookLogRules.ScaleOf`, the cook log's own reader of a typed scale, with each part at most 1,000,000; left out it is 1. The tool does no arithmetic and sends the numerator and denominator the reader gives. A scale that is not above 0 or not a number is refused as `scale`.
6. **Eaters.** A verdict names an eater by id. `get_week_plan` already returns the household's eaters with their ids (`eaterRefs`, [0063](0063-mcp-week-plan-tools.md)) for any token, so no tool is added; the description of `log_cook` points to it. The eater must be in the household, as in the app.
7. **Refusals say which field or eater was wrong, and that nothing was logged.** The tool reads the ids, date, scale and verdict names itself and names the field (`verdicts[1].eaterId is not an id`). Of what the handler refuses, an unknown or repeated eater and a verdict note that is too long now say which eater: `CookLogVerdictInvalid` and `CookLogNoteTooLong` carry the eater's id (null for the entry's own note). The web API's problems are unchanged.
8. **It never edits or deletes.** The tool adds an entry and has no way to change or remove one; changing and deleting stay in the app. The answer gives the new entry's id, the date, the scale, the note and each verdict with the eater's name.

## How "AI proposes, people approve" is met

Hard rule 3 says AI output is saved only as a Proposal the user accepts. As in [0062](0062-mcp-shopping-list-changes.md), [0063](0063-mcp-week-plan-tools.md) and [0064](0064-mcp-save-recipe.md), the member's own assistant, not a model Kung Food calls, acts with a token the member chose to give this permission, on `/account`; the approval is that permission and the confirmation the assistant's client asks before it runs a tool that is not read-only. It is not an approval of each entry inside Kung Food, and a client that runs tools without asking turns the check off. The description tells the model to log only what the person said was cooked, and to give a verdict only when the person said it. What the permission buys is that an entry is small and additive, the person sees it at once in the recipe's "Cooked" section where Edit and Delete remain, and no entry is changed or lost by the tool. There is no quantity arithmetic: the scale is the person's own, read by the cook log's reader.

## Costs accepted and limits

1. Verdicts are what the planner reads, so a wrong one an assistant invents shifts later proposals until the person fixes the entry in the app. The description warns against it; nothing checks that a person said it.
2. An entry made through the tool does not record that an assistant made it: the cook log has no field for who recorded it beyond the account, and this change adds none.
3. The tool cannot answer a planned meal, so a meal on the plan the assistant logs a cook of still shows as not cooked until answered in the app.
4. A token with `ChangeCookLog` can add any number of entries to any recipe of the household; they can be deleted in the app.
5. The default date is the server's UTC date, which may be a day ahead or behind the person's; the assistant is told to give the date when it knows it.
