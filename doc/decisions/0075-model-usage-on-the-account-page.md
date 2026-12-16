# 0075: A household's model usage is on the account page

Date: 2026-12-14. Status: accepted.

## Context

[ADR 0023](0023-model-gateway.md) caps what a household may spend on model calls each calendar month and left "no usage screen, no endpoint for usage". A household that hits the cap (`model-budget-spent`, [ADR 0025](0025-model-fallback-for-imports.md)) has no way to see why or when it ends. Issue 308.

## Decision

1. **`GET /api/households/{householdId}/model-usage`** sends the existing `GetModelUsage` query through the bus. Any member may read it (`HouseholdMember`). It answers `modelConfigured`, `budgetSpent`, `spentUsd`, `capUsd`, `calls` and `resetsAt`.
2. **The unit is US dollars**, the unit the cap and the recorded cost are stored in. Values go to the client exactly as stored; the page rounds to the cent only when showing them, and shows a spend under a cent as "less than $0.01". No conversion and no arithmetic happen in the web app or the API.
3. **The reset is the end of the current `UsageMonth`**, the first instant of next month in UTC, the same boundary `ModelCaller` and the cap use. The page shows the day with "(UTC)".
4. **`budgetSpent` comes from `ModelBudget.IsSpent`**, so the page repeats no rule (a cap of zero is always spent).
5. **No model set up is stated, not hidden.** Imports say nothing about an unavailable model; they quietly keep the code's reading. A usage figure against a cap would mislead on a server with no provider, so the section says one sentence, "No model is set up on this server.", and no figures. `IModelGateway` gains `IsConfigured` (false for provider `None` or a provider with no client) and the summary carries it.
6. **The section is read only and online only**: one sentence in the account page's Model usage section, with a short explanation behind an info popover. When it cannot be loaded it says so. (Added later: see [0089](0089-account-and-import-in-rows.md): the section is one row, "This month", and the sentences are shorter.)

## Not done

Changing the cap, a household's own key, usage per member or per import, earlier months.
