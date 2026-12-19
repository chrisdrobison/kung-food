# 0065: Households are kept apart in the data source and its tests, without row-level security

Date: 2026-12-13. Status: accepted. Supersedes [0013](0013-row-level-security.md). Built by issue 256.

## Context

[ADR 0007](0007-household-scoping.md) scopes every message and every port method to a household. [ADR 0013](0013-row-level-security.md) added Postgres row-level security (RLS) behind it, to catch one mistake: a repository query that forgets its household. It never claimed more; a compromised application can set the session's household to anything.

What that second line has cost since:

1. Every repository call opens a transaction and runs `set_config` first, at 87 call sites in 16 repositories.
2. Four flows find a row before a household is known (an account's memberships, an invitation, a calendar feed, an access token). Each needed a setting and a narrow policy of its own.
3. The food reindex has to switch forced RLS off and on for three recipe tables. That `ALTER TABLE` deadlocked with a recipe delete (issue 247) and is a suspect in issue 254.
4. Tests need two database roles, a guard with a list of exemptions, and a setup that a superuser connection silently bypasses.

What has changed:

1. Kung Food is self-hosted. An install usually holds one household or a few that know each other, not strangers on a shared service.
2. Use cases are now tested on real Postgres, slice by slice, with a two-household test in each. A forgotten filter fails a test that runs the real query.

## Decision

1. **RLS is removed.** A migration drops the `household_isolation` policy from its 28 tables and the four narrow policies (`own_memberships_read`, `find_by_token_hash`, both `find_by_secret_hash`), disables RLS on those tables and drops the setting-reading functions.
2. **The application role stays.** The application still connects as `kungfood_app`: not a superuser, owns no table, no access to `__EFMigrationsHistory` or `FoodSeedStates`. That is least privilege and costs nothing to keep.
3. **A query filter on every household entity.** Each entity with a `HouseholdId` (and `Households` by its `Id`) has an EF Core query filter that reads the household the context is working in. `InHouseholdAsync` sets that household for the length of the call and no longer opens a transaction or sends a statement. With no household set, the filter matches no row, as an unset setting did under 0013.
4. **A write check.** `SaveChanges` refuses an added or changed row whose household is not the one the context is working in. This replaces the policies' `WITH CHECK`.
5. **Named opt-outs.** The four flows that find a row before a household is known ignore the filter by name, in one method each, and then work in the household they found. Nothing else ignores it. Added later: a fifth, cookbook shares, see [0094](0094-sharing-a-cookbook-with-a-household.md). Added later: the storage checks list the ledger across households, see [0137](0137-storage-ledger.md).
6. **Raw SQL names the household.** Query filters do not reach raw SQL (the recipe list, tags, search and ingredient-line queries, the shopping list and week plan statements). Every raw statement that reads or writes a household table carries `"HouseholdId" = {householdId}`; they do today.
7. **A guard.** One test fails when an entity with a `HouseholdId` has no filter, and when a raw statement in the Postgres data source touches a household table without naming `"HouseholdId"`. It replaces `RowLevelSecurityGuard`.
8. **Two households in every repository's tests.** Each repository has a test on real Postgres where a second household reads nothing of the first's and cannot change it. These are the `*UnderRowLevelSecurity` tests, renamed for what they prove.
9. **The reindex stops altering tables.** `FoodCatalogueLoader.ReindexAsync` reads and writes the three recipe tables as their owner with no policy in the way.
10. **Order.** Points 3 to 8 are built and merged first, with RLS still on, so both lines hold at once. The removal (points 1 and 9) is a second pull request.

## Costs accepted

1. Nothing in the database refuses a wrong query. A mistake that is in both a repository and its test reaches production. Under 0013 it returned nothing.
2. Raw SQL is protected by a text check and by tests, not by a mechanism. A statement the guard's pattern does not recognise is on its author and reviewer.
3. A repository method that writes more than once got a transaction for free from `InHouseholdAsync`. Each such method is checked in the removal and opens its own where it must be atomic.
4. A database restored from a backup taken before the removal migration still has the policies; the migration drops them when it runs.

## Not chosen

1. **Keeping RLS.** The costs above recur with every table and every flow that crosses households, for a risk the Postgres use-case tests now cover and a deployment where the blast radius is small.
2. **Access checks at the HTTP edge only.** The edge already checks membership (hard rule 16). The mistake RLS caught is a query without its household, which passes every edge check. The replacement has to sit where the query is written.
3. **RLS on the most sensitive tables only.** Every cost stays (two roles, the per-call setting, the reindex) for part of the protection.
4. **Query filters alone.** They do not reach raw SQL or writes, hence points 4, 6 and 7.
