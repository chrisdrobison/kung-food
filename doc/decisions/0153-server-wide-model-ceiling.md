# 0153: Server-wide model ceiling: one saved setting, checked in the model caller after the household's budget

Date: 2026-12-20. Status: accepted.

## Context

Issue 463, the thirteenth slice of epic 450 ([the plan](../plans/11-instance-admin.md#slices)), on [ADR 0145](0145-admin-households-and-model-budgets.md) and [ADR 0023](0023-model-gateway.md). Each household has a monthly budget, but a server of many households spends the sum of them. An admin needs one limit on what every household together may spend, and a way to pause built-in AI on the whole server.

## Decision

1. **The ceiling is one nullable column, `ServerSettings.ModelCeilingUsd`,** `numeric(10,2)` with a check from 0 to 10,000, and has no configuration key: null means no ceiling, which is how a server starts. Its amount is a budget's (`ModelBudget.IsValidAmount`, 0 to 10,000 in whole cents), and anything else is the existing 400 `budget-invalid`, checked with the other settings before anything is saved. $0 pauses built-in AI on the whole server.
2. **A pure rule, `ModelCeiling.IsReached`,** is true at or over the ceiling, so $0 is reached at once.
3. **`ModelCaller` checks it after the household's budget.** A household over its own budget gets `model-budget-spent` even when the ceiling is reached too. Then it reads the saved ceiling; with none it reads no total. Otherwise it sums `ModelCalls.CostUsd` across every household for the same UTC month (`IModelCeilingRepository.SpendAsync`, naming `IgnoreQueryFilters()` as the Overview's sum does) and, when reached, returns `ModelCeilingReached` before the gateway is called. `GetModelUsage` asks the same rule for `ServerPaused`.
4. **The refusal is a 429 `model-ceiling-reached`,** like `model-budget-spent`: the model was not asked and it starts again on the 1st. The account page reads "AI is paused on this server until 1 January (UTC)" before a spent budget; "AI is not included" ($0 budget) still comes first.
5. **It is saved with the other server settings** by the one Save on the Settings page, after the budget and the quota, under the same advisory lock. `model-ceiling-set` (target kind `server`, id `Guid.Empty`, name `Model ceiling`, details such as `$20.00`) and `model-ceiling-cleared` (no details) are recorded in the same transaction, only when the value changed. Unlike the default budget, it can be cleared.
6. **The Overview reads it in its one call.** The spend tile keeps the spend and adds the ceiling, or when AI starts again once it is reached.

## Costs accepted

1. With a ceiling saved, every model call costs one more query: a sum over the month's calls of every household. The index is by household and time, so it reads the table's calls; that is cheap at the size of a self-hosted server. Without one it costs a read of the settings row.
2. Calls racing at the ceiling may each pass the check, so the total can pass the ceiling by one call each, as ADR 0023 accepts for a household's budget.

## Not chosen

1. **A configuration key for a starting value.** The default must be no ceiling, and a setting that exists only to be unset is noise; the Settings page is the one place.
2. **A running total kept in a row.** A second figure to keep right with every call; the sum is cheap at the size of a self-hosted server and has nothing to drift.
3. **Splitting the ceiling across households.** The budgets already do that; the ceiling is the one limit that does not depend on how many households there are.
