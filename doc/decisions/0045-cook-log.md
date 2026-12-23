# 0045: Cook log

Date: 2026-12-10. Status: accepted.

## Context

Issue 194. The planner (phase 2) needs to know what a household cooked, when, at what scale and what each eater thought. A bare star rating is not enough: a verdict belongs to an eater, not to a recipe. This slice records that a recipe was cooked and shows it on the recipe. No AI is involved.

## Decision

1. **What an entry is.** `CookLogEntry` in `KungFood.Domain/CookLog`: id, recipe id, date cooked (`DateOnly`), scale (an exact `Rational`, default 1), an optional note, who recorded it (account id) and when, and its verdicts. A verdict is an `EaterVerdict`: eater id, the eater's name at the time, one of `Loved`, `Liked`, `Tolerated`, `Refused`, and an optional short note. No verdict is no row. At most one verdict per eater per entry. Members are eaters too (their eater id is their account id).
2. **Rules** (`CookLogRules`). The date is required, not before 1900-01-01 and not after the server's UTC date plus one day: the client sends the calendar date of the person's own day, and the one day of grace lets a phone ahead of UTC record "today". The scale is a numerator and denominator, each 1 to 1,000,000, both left out meaning 1. A note is at most 1000 characters, a verdict's note at most 200; blank means none. A verdict's eater must be in the household when the entry is saved; a change may keep a verdict for an eater who has since left, as it was.
3. **The summary is computed, not stored.** A recipe's last cooked date, times cooked and each eater's latest verdict (newest date cooked, then newest recorded time) come from its entries each time they are read (`CookLogRules.Summarise`). The recipe list's last cooked date comes from one grouped query. Nothing is denormalised onto the recipe, so the recipe's versions, content key, export and archive are unchanged. Entries are not versioned; deleting a recipe deletes its entries and verdicts.
4. **Storage.** Tables `CookLogEntries` (HouseholdId, Id, RecipeId, CookedOn, ScaleNumerator, ScaleDenominator, Note, RecordedBy, RecordedAt; check `CK_CookLogEntries_Scale`; index on `(HouseholdId, RecipeId, CookedOn)`) and `CookLogVerdicts` (HouseholdId, EntryId, EaterId, EaterName, Verdict, Note; primary key on the first three). Foreign keys to `Households`, `Recipes` and `CookLogEntries` cascade on delete. There is no foreign key to eaters or accounts, so a verdict outlives the eater. Both tables carry `HouseholdId` with row-level security enabled and forced and the `household_isolation` policy, written in the migration `AddCookLog`.
5. **Use cases** (slice `CookLog`, one `CookLogHandlers`): list a recipe's entries (newest first), record, change (the whole entry is replaced; who recorded it and when stay) and delete. A recipe or entry of another household reads as not found. `GetRecipe`, `UpdateRecipe` and `RestoreRecipeVersion` attach the summary; `ListRecipes` attaches the last cooked date.
6. **HTTP.** `CookLogController` under `/api/households/{h}/recipes/{r}/cook-log`, household member policy: `GET` 200 a list of entries; `POST` 201 with `Location`; `PUT {entryId}` 200; `DELETE {entryId}` 204. `RecipeDetail.cookLog` (`lastCookedOn`, `timesCooked`, `verdicts`) and `RecipeListItem.lastCookedOn` are left out when the recipe was never cooked. Problems (in [problems.md](../problems.md)): `no-such-cook-log-entry` (404), `cook-log-date-invalid` (400, `reason` `missing`, `future` or `too-old`), `cook-log-scale-invalid` (400), `cook-log-note-too-long` (400), `cook-log-verdict-invalid` (400, `reason` `unknown-eater` or `repeated-eater`). A missing recipe is the existing `no-such-recipe`.
7. **The web app** (`features/cookLog/`). **I cooked this** sits beside Cook on the recipe page and below the last step in cook mode (its sheet opens inside the night theme through `AppSheet`'s `portal`). The sheet has a date (a date input, today by default, no later than today), the scale (prefilled from the scale chosen on the recipe, said in words), a note and one row per eater with a select (no verdict, Loved, Liked, Tolerated, Refused) and, once a verdict is chosen, an optional note. A "Cooked" section on the recipe page shows when it was last cooked in words ("3 days ago", then the date), how many times, each eater's latest verdict as a chip whose text names the verdict, and the entries newest first with Edit and Delete (Delete asks first). The recipe list shows a quiet "Cooked 3 days ago" line. Relative dates are worked out on the device.
8. **Online only for changes.** Recording, changing, deleting and reading the entries need a connection; offline the button is disabled and says why. The summary rides in the `RecipeDetail` already kept for offline use and the list item keeps `lastCookedOn`, so both still show offline.
9. **Tests.** Specs through in-memory fakes (`InMemoryCookLogRepository` forgets entries when the recipe goes); the API in process; Postgres, row-level security and the cascade in the Integration tier, with one round trip over the API; Vitest on the section, the sheet and the list; one Gherkin journey.

## Costs accepted

1. A verdict keeps the eater's name from when it was given, so a renamed eater shows the old name until a new verdict is given.
2. The summary reads every entry of the recipe on each recipe read. Fine for the few entries a recipe collects; a stored summary is the change if that grows.
3. Entries are not part of a recipe's versions, the export or the archive, so a restored archive starts with empty logs.
4. The date allows one day past the server's UTC date, so a recipe can briefly be dated "tomorrow" in the server's own calendar.

## Left for later

Per-eater ratings over time in the planner, a "How did it go?" prompt after a planned meal (built in [ADR 0054](0054-how-did-it-go.md)), export and archive of the log, search over entry notes, and a cook log page across recipes.

## Not chosen

1. **A star rating on the recipe.** It cannot say who liked it.
2. **Storing the summary on the recipe.** It would make every cook a recipe edit and a new version.
3. **The cook date as a timestamp.** What matters is the day the person lived, not an instant.

Addendum: the cook log is in the archive and restored by [ADR 0069](0069-cook-log-in-the-archive.md).

Added later: after a new cook is saved the sheet asks what is left in the pantry, see [ADR 0104](0104-what-is-left-after-cooking.md).

Added later: see [0173](0173-the-recipe-page-and-how-it-went.md): the summary also gives the newest note, the entries are in the panel "How it went", and a verdict is chosen with four buttons.
