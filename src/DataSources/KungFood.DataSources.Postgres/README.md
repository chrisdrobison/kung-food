# KungFood.DataSources.Postgres

The PostgreSQL data source: the EF Core context, the migrations, the adapters for the repository ports, and Wolverine's Postgres message store.

## References

`Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`A_data_source_cannot_reference_Application`, `DependencyRules`).

## Rules

1. Adapters are `internal sealed` classes that implement a port. Its entities are named for the thing (`Eater`), with no `Row` or `Entity` suffix ([hard rule 13](../../../CLAUDE.md#hard-rules)).
2. Every query is scoped by `householdId`, and another household's data reads as absent ([ADR 0007](../../../doc/decisions/0007-household-scoping.md)). Accepting an invitation is the exception: it finds the row by token hash, ignoring the filter in that one method, then acts in that invitation's household ([ADR 0014](../../../doc/decisions/0014-invitations.md)).
3. It registers itself with `AddKungFoodPostgres`, and gives Wolverine durability with `UseKungFoodPostgres` ([ADR 0004](../../../doc/decisions/0004-ports-and-adapters-layout.md)).
4. The Migrator applies the migrations. Nothing creates a schema at request time.
5. Households are kept apart by the context, not by the database ([ADR 0065](../../../doc/decisions/0065-household-scoping-without-row-level-security.md)). `KungFoodDbContext` has a current household that `InHouseholdAsync` sets for the length of its work and restores after (it opens no transaction and sends no statement); every entity with a `HouseholdId`, and `Households` by `Id`, gets a query filter on it in `OnModelCreating` (no household set matches no row), and `SaveChanges` throws for an added, changed or deleted row of another household. A new household entity needs nothing more than the `HouseholdId` property. Only the seven flows that find a row before its household is known, or read across households, call `IgnoreQueryFilters()`, each in named methods (`HouseholdRepository.ForAccountAsync`, `AdminAccountRepository.ListAsync` (an instance admin's list of accounts reads each one's household names and roles, never anything inside a household, [ADR 0134](../../../doc/decisions/0134-instance-admin.md)), `InvitationRepository.AcceptAsync`, `CalendarFeedRepository.FindHouseholdAsync`, `PublicCookbookLinkRepository.FindByTokenAsync`, `AccessTokenRepository.FindAsync`, and in `CookbookShareRepository` `AcceptAsync` and `ReadBy`, which `FindAsync`, `ListReadAsync` and `LeaveAsync` use), and then work inside the household they found. A cookbook share's row is in the household that has the cookbook; the reading household finds it by comparing `SharedWithHouseholdId` to its own id, never by the filter ([ADR 0094](../../../doc/decisions/0094-sharing-a-cookbook-with-a-household.md)). The application still connects as `kungfood_app`: not a superuser, owns no table, no access to `__EFMigrationsHistory` or `FoodSeedStates`.
6. A raw statement (`SqlQuery`, `ExecuteSql*`, `FromSql*`) gets no filter: if it reads or writes a household table it names `"HouseholdId"`. `HouseholdScopeGuard` fails a household entity with no filter and a raw statement that does not; `ExecuteUpdate` and `ExecuteDelete` are LINQ and are filtered.
7. `InHouseholdAsync` gives a method no transaction. A method that writes more than once, or takes a lock (`FOR UPDATE`, `pg_advisory_xact_lock`) and then works, or sets a transaction-local setting, uses `InHouseholdTransactionAsync`, which joins the transaction already open on the context (Wolverine's) or opens one. A single `SaveChanges`, `ExecuteUpdate` or `ExecuteDelete` is already atomic and needs none.

## Where things go

One folder per slice: `Eaters/EaterRepository.cs`, `Eaters/Eater.cs`, `Eaters/EaterMapping.cs`; a slice with a tree of tables keeps them together, as `Recipes/` does. `RecipeVersions` keeps one JSON snapshot of a recipe per save (`RecipeSnapshots.cs` maps it, with quantities as decimal strings), written in the same transaction as the recipe ([ADR 0017](../../../doc/decisions/0017-recipe-versions-as-snapshots.md)). A recipe saved from an import keeps its provenance as five nullable `Provenance*` columns on `Recipes`; `ReplaceAsync` never writes them ([ADR 0024](../../../doc/decisions/0024-saving-an-import-with-provenance.md)). Migrations are in `Migrations/`. To add one, see [CLAUDE.md](../../../CLAUDE.md#commands).

`Recipes/RecipeSearch.cs` is the `RecipeSearch` table, one row per recipe ([ADR 0037](../../../doc/decisions/0037-recipe-search.md)): the folded `Title` and `Text`, and a weighted `tsvector` `Vector`, with GIN indexes (`gin_trgm_ops` on `Text`) and a cascade from `Recipes`. EF never writes it: `RecipeRepository` upserts it with one SQL statement after `AddAsync` and `ReplaceAsync`, in the same transaction, because `unaccent` is not immutable and cannot be a generated column. `SearchAsync` is hand-written SQL (`RecipeSearchHit` is its row) that runs in a household transaction, because it sets `pg_trgm.word_similarity_threshold` for it.

`DataProtection/` holds the `DataProtectionKeys` table's entity and `DataProtectionKeyStore` ([ADR 0109](../../../doc/decisions/0109-data-protection-keys-in-postgres.md)): the host's own data protection keys, no household, keyed by data protection's friendly name, with the key element as text, already sealed by the host and never opened here. `KeepAsync` is `INSERT ... ON CONFLICT ("Name") DO NOTHING`.

## Tests

`RecipePhotos/` holds the `RecipePhotos` table's entity and `RecipePhotoRepository` ([ADR 0033](../../doc/decisions/0033-recipe-photos.md)): one row per recipe (key household and recipe, unique on household and photo id), the state and failure as strings, the variants as a `jsonb` list, and a cascade from `Recipes`. `ReplaceAsync` returns the photo it replaced so its blobs can be removed; `MarkReadyAsync` and `MarkFailedAsync` change a row only while it is still the named photo and still processing.

The adapters run against real Postgres, started by the AppHost:

```
./build.ps1 Test-Integration
```

It needs Docker.

`Recipes/` also holds a recipe's yield, minutes and notes as columns of `Recipes` and as optional members of `RecipeSnapshot` (`YieldSnapshot`), so a version saved before them reads as having none ([ADR 0035](../../../doc/decisions/0035-yield-times-and-notes.md)).

Recipe tags ([ADR 0038](../../../doc/decisions/0038-recipe-tags.md)): `Recipes` has `Tags` (labels as typed) and `TagKeys` (`TagKey.Of` of each, written by the adapter), both `text[]`, a GIN index on `TagKeys` and the check constraint `CK_Recipes_Tags`. The list filter is `"TagKeys" @> {keys}`; `ListTagsAsync` groups `unnest("TagKeys", "Tags")` by key. Snapshots keep `Tags`; import draft snapshots keep `SuggestedTags`; both read as none when absent.

Cookbooks ([ADR 0041](../../../doc/decisions/0041-cookbooks.md)): `Cookbooks/` holds the entities `Cookbook` and `CookbookRecipe` and `CookbookRepository`. Both tables carry `HouseholdId`; `IX_Cookbooks_HouseholdId_NameKey` is unique; `CookbookRecipes` cascades from `Cookbooks` and from `Recipes`. Changes to a cookbook's recipes lock its row (`FOR UPDATE`) and rewrite `Position` densely from 0.

Cook log ([ADR 0045](../../../doc/decisions/0045-cook-log.md)): `CookLog/` holds the entities `CookLogEntry` and `CookLogVerdict` and `CookLogRepository`. Both tables carry `HouseholdId`; deleting a recipe cascades to its entries and verdicts, and a verdict has no foreign key to eaters.

Shopping list ([ADR 0048](../../../doc/decisions/0048-shopping-list.md)): `Shopping/` holds the entities `ShoppingList`, `ShoppingItem` and `ShoppingContribution` and `ShoppingListRepository`, whose `UpdateAsync` makes the household's list row if missing, locks it with `FOR UPDATE`, applies a pure change and rewrites the household's items and contributions in one transaction. Quantities and scales are `numeric` fractions as on recipe lines. All three tables carry `HouseholdId`; there is no foreign key to recipes or foods.

Week plan ([ADR 0051](../../../doc/decisions/0051-week-plan-by-hand.md)): `Planning/` holds the entities `WeekPlan` and `PlannedMeal` and `WeekPlanRepository`, whose `UpdateAsync` takes an advisory lock for the household and week, applies a pure change and rewrites that week's meals in one transaction. Scales are `numeric` fractions. Both tables carry `HouseholdId`; there is no foreign key to recipes or eaters. `WeekPlans.AddedToShoppingAt` (nullable, migration `AddWeekPlanAddedToShoppingAt`, [ADR 0052](../../../doc/decisions/0052-shopping-list-from-a-week.md)) says when the week was last put on the shopping list.

Archive restores ([ADR 0043](../../../doc/decisions/0043-bringing-an-archive-back-in.md)): `ArchiveRestores/` holds the entity `ArchiveRestore`, its mapping (the summary is stored as `jsonb`) and `ArchiveRestoreRepository`, whose state changes are single conditional updates (queued or running to running, running to done, queued or running to failed) that clear the kept upload's blob id. `RecipeRepository.AddAsync` clears the change tracker when a save fails so one failed recipe does not spoil the next save in the same scope.

Cookbook activity ([ADR 0099](../../../doc/decisions/0099-activity-of-a-shared-cookbook.md)): `CookbookActivity/` holds the entity `CookbookActivityRead` and `CookbookActivityRepository`. `CookbookRecipes.AddedAt` and `AddedBy` and `RecipeVersions.SavedByHouseholdId` and `TagsOnly` are what it reads; `ListAsync` reads the owner's household and projects without `Snapshot`, taking the newest 200 of each kind. `CookbookActivityReads` carries the reading person's `HouseholdId`, so it is read and written in that household; its row for a cookbook of another household is made by one raw statement (`INSERT ... SELECT ... ON CONFLICT DO UPDATE SET "SeenThrough" = GREATEST(...)`) that names `"HouseholdId"`, never moves a mark back, writes nothing for a cookbook that is gone, and lets two at once take turns. It cascades from the household, the account and the cookbook.

## Food catalogue

`Foods/` also holds `HouseholdFoodWeights` (entity `HouseholdFoodWeight`, `HouseholdFoodWeightRepository`, [ADR 0130](../../../doc/decisions/0130-household-food-weights.md)): a household's own weight of one measure of a catalogue food, `Grams` as `numeric(8,1)`, keyed by household and a surrogate id, with a unique index on household, food, measure and preparation (nulls not distinct) and a partial unique index on household, food and preparation for the volume measures. `SaveAsync` and `RemoveAsync` take an advisory lock per household and food and replace the rows a volume weight stands for. The food is not a foreign key.

`Foods/` holds the tables `Foods`, `FoodNames`, `FoodPortions` and `FoodSeedStates` (shared reference data: no household, the app role may only read the first three; `FoodPortions` and `Foods.FdcId` hold what a cup, a spoon or one of a food weighs from USDA, [ADR 0046](../../../doc/decisions/0046-food-weights.md)), `PostgresFoodCatalogue` (loaded once, kept in memory), and `FoodCatalogueLoader`, which the migrator calls after the migrations: it upserts the seed (a food's portions are replaced only when they differ, so a rerun writes nothing) and, when the seed's hash changed, rebuilds the food columns of every `RecipeSearch` row ([ADR 0044](../../../doc/decisions/0044-food-catalogue.md)). `RecipeRepository` fetches the catalogue before opening the household transaction and `Recipes/RecipeSearchFoods.cs` writes the food columns. The rebuild first takes `LOCK TABLE "Recipes" IN SHARE ROW EXCLUSIVE MODE`, so a recipe write waits for it rather than deadlocking with it or having its food names overwritten from older lines (issue 247).
