# CookLog

"I cooked this": entries with a verdict per eater. Decisions: [ADR 0045](../../../doc/decisions/0045-cook-log.md), [ADR 0054](../../../doc/decisions/0054-how-did-it-go.md).

## Rules

1. `CookLogEntry` (Domain) holds the date cooked, an exact scale, a note and its `EaterVerdict`s. `CookLogRules` checks them and computes the `CookLogSummary` (last cooked, times cooked, each eater's latest verdict, the newest note) from the entries. Nothing is stored on the recipe; the Recipes handlers attach the summary and the list's last cooked date.
2. Tables `CookLogEntries` and `CookLogVerdicts`: household id on both, cascade from `Recipes` and `CookLogEntries`, no foreign key to eaters.
3. `CookLogEntry.PlannedMealId` (nullable, no foreign key, unique per household where set) says which planned meal an entry answers. `RecordCookLogEntry` may carry a `PlannedMealReference` (week and meal id); the handler checks it against `IWeekPlanRepository` before adding (the meal is in the household's week, is a recipe meal of this recipe, has no entry) and clears a skip on it.
4. Planning reads this slice through `ICookLogRepository` only: `ListForPlannedMealsAsync`, `ListLastCookedAsync` and `ListRecentVerdictsAsync`, each one query.
5. The log is exported in the archive and restored by Archives ([ADR 0069](../../../doc/decisions/0069-cook-log-in-the-archive.md)); change the three together.
6. `CookLogVerdictInvalid` and `CookLogNoteTooLong` carry the eater's id (null for the entry's own note) so the MCP `log_cook` tool can name the eater ([ADR 0070](../../../doc/decisions/0070-mcp-log-cook.md)).
7. Changes are online only. The summary is in the kept `RecipeDetail`, so it shows offline.

## Where things are

`CookLogController` serves `/recipes/{r}/cook-log`. Web app: `features/cookLog/` (`CookHistoryPanel.vue` on the recipe page, [ADR 0173](../../../doc/decisions/0173-the-recipe-page-and-how-it-went.md); `CookLogDialog.vue` on Tonight, the plan and the recipe list, which takes a planned meal's date, scale and eaters; cook mode's own "How was it?" screen, `features/recipe/cook/CookHow.vue`. All use one form, `useCookLogForm.ts`, and after a new cook go on to the pantry's "What is left?" step, [ADR 0104](../../../doc/decisions/0104-what-is-left-after-cooking.md)).
