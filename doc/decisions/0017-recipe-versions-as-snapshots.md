# 0017: A recipe keeps one full snapshot per save

Date: 2026-12-08. Status: accepted.

## Context

Issue 118: every save of a recipe is a version, history lists them with who saved each and when, a diff reads in recipe terms, and an earlier version can be restored. The recipe is a tree over five tables, and a version must give back every id, quantity and order exactly ([hard rule 4](../../CLAUDE.md#hard-rules)). A save is the optimistic-concurrency unit already (`Version` on `Recipes`), so versions line up with it.

## Decision

1. **A snapshot per save.** Table `RecipeVersions`: primary key recipe id and version, the household id, the account that saved it, when, and the recipe's content as `jsonb`. Creating a recipe writes version 1; every update and every restore writes the next. Nothing is ever updated or removed, except that deleting a recipe removes its versions (cascade).
2. **The snapshot is the whole content**: title, creation time, and the groups, lines and steps with their ids, in order. A quantity is its numerator and denominator (and the range's upper bound) as decimal strings, never JSON numbers, so a numerator beyond a `long` survives.
3. **Same transaction, by construction.** `IRecipeRepository.AddAsync` and `ReplaceAsync` take who saved it and write the version row in the same `SaveChanges` as the recipe, inside the household's transaction ([ADR 0013](0013-row-level-security.md)). There is no separate port method to forget, and a refused (stale or foreign) replace writes nothing.
4. **Row-level security.** `RecipeVersions` has the forced `household_isolation` policy like the other recipe tables.
5. **The diff is computed, not stored.** `RecipeDiff.Between` (domain, pure) compares two snapshots, matching groups, lines and steps by id, and returns typed changes. It compares quantities for equality only. Storing snapshots lets any two versions be compared, and a better diff later applies to old history.
6. **Restore is an ordinary save.** It rebuilds the recipe from the snapshot with the snapshot's ids, keeps the recipe's creation time, and saves it as the next version, from the version the caller last saw (the same conflict rule as an update). History is never rewritten.
7. **Who saved.** The row holds the account id. The handler reads display names from the account port, so the data source needs no join and no knowledge of the application layer. An account that is gone shows as no name.
8. **No backfill.** There is no production data. A recipe with no stored versions lists an empty history.

## Costs accepted

1. Storage grows by one copy of the recipe per save. A recipe is a few kilobytes of text, so this is small next to a photo, and the table can be pruned or compressed later.
2. History is online only in the web app; versions are not kept in the offline store.
3. The snapshot's JSON shape is a stored format. A change to it needs a reader for the old shape. A new recipe field is added to the snapshot and read as absent from older rows.
4. No foreign key from the saving account: accounts are not deleted today, and the row is a record of who acted.

## Not chosen

1. **An event log of edits.** Rebuilding a version means replaying events, every edit command would need a stable event shape, and a restore or a diff of two distant versions replays the lot. The recipe is small, so replay buys nothing.
2. **Temporal tables or triggers over the five recipe tables.** Postgres has no built-in system-versioned tables. A trigger per table gives rows that must be re-joined into a recipe, loses who saved, and hides the write from the code and the tests.
3. **Storing a diff per save.** It makes any comparison other than neighbours a chain of patches, and a mistake in the diff code is stored for ever.
4. **Versions in the recipe tables themselves** (a version column on every row). Every read would filter by version, and the optimistic-concurrency update would touch every row.
