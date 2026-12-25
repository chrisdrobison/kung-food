# 0145: Admin households and model budgets: one service answers the budget, the list is one named cross-household read

Date: 2026-12-20. Status: accepted.

## Context

Issue 457, the seventh slice of epic 450 ([the plan](../plans/11-instance-admin.md#slices)), on [ADR 0141](0141-sign-up-mode.md) and [ADR 0023](0023-model-gateway.md). An admin needs to see how big each household is and what it spent on models, change what a household may spend without restarting the server, and turn built-in AI off for one household. Until now the cap was one `ModelBudget` singleton built from `Models:MonthlyCapUsd` at start-up.

## Decision

1. **Which budget a household has, in order:** its own (`Households.ModelBudgetUsd`), else the saved server default (`ServerSettings.MonthlyModelBudgetUsd`), else `Models:MonthlyCapUsd`. Both columns are `numeric(10,2)`, null meaning never saved, with a check from 0 to 10,000. One interactor service, `ModelBudgets`, answers it; `ModelCaller` and `GetModelUsage` ask it on every call instead of the `ModelBudget` singleton, which stays registered as the starting value. A change is read on the next call: nothing is cached.
2. **A budget amount is a pure rule on `ModelBudget`:** 0 to 10,000 US dollars in whole cents (`IsValidAmount`). Anything else is the 400 problem `budget-invalid`, checked in the handler before any write.
3. **The server default can be changed, not cleared; a household's own budget can be cleared.** Clearing returns the household to the default. A budget of $0 is a budget: the household's usage row reads "AI is not included for this household." instead of a spent budget.
4. **Writes take the sign-up mode's advisory lock and write their audit entry in the same transaction.** `model-budget-default-set` (target kind `server`, id `Guid.Empty`, name `Model budget`, details such as `$2.00`), `household-budget-set` (kind `household`, the household's id and name, details the amount) and `household-budget-cleared` (same target, no details). Saving what is already there changes and records nothing and succeeds. The household column is written inside that household's own scope (`InHouseholdTransactionAsync`); an unknown household is the existing 404 `no-such-household`. No recent sign-in is needed.
5. **The Households list is one more named method that calls `IgnoreQueryFilters()`:** `AdminHouseholdRepository.ListAsync`, added to the Postgres README's list. It reads household names, owners' emails, counts of members, eaters, recipes and recipe photos, and the month's spend, never a title or anything inside a household. A household matches a search when its name or any member's email contains it, ignoring case, with `%`, `_` and `\` literal. Order is `newest` (created newest first, unknown last, then name, then id) or `spend` (highest first, then name, then id); a page is 50.
6. **`Households.CreatedAt` is a nullable `timestamptz`,** set from the handler's `TimeProvider` where a household is made (`Household.StartedBy`), null for an older one and shown as unknown.
7. **The configuration setting is only the starting value.** `ModelsOptions.MonthlyCapUsd`'s description and the configuration reference say a saved default on the Settings page wins.

## Costs accepted

1. Every model call and every usage read costs one more query for the budget, a primary-key read of the household and the one settings row.
2. A household's spend and counts are read with correlated subqueries per page, not kept as totals. A page of 50 is cheap at the size of a self-hosted server.
3. There is no way back to "never saved" for the server default from the web app.

## Not chosen

1. **Keeping the singleton and replacing it on a save.** A second server instance, or a test host, would keep the old value; reading on each call has no state to go stale.
2. **A cache with a short expiry.** A saved budget would take a while to apply, and one indexed read is cheaper than getting invalidation wrong.
3. **A `Budget` value object on the household in Domain.** The household record would carry a money setting no member's flow reads.
4. **Counting through the household repositories.** Each is scoped to one household; a list across all of them is the named exception, not a loop of scoped calls.

Added later: see [0186](0186-admin-in-blue-with-what-needs-a-look-first.md): a household opens in a side panel where its budget and quota are set, and suspending offers Undo in place of a question.
