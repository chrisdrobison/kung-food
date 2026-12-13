# 0013: Postgres row-level security is the second line behind household scoping

Date: 2026-12-07. Status: superseded by [0065](0065-household-scoping-without-row-level-security.md).

## Context

[ADR 0007](0007-household-scoping.md) scopes every message and every port method to a household. That is a rule each repository must follow, and a query that forgets its `HouseholdId` filter would return another household's rows. Issue 45 asks the database to refuse that too. Row-level security (RLS) filters and checks rows by a setting on the session, so a forgotten filter returns nothing and a stray write is refused. It protects against a mistake in the data source. It does not protect against a compromised application, which can set the setting to any household.

## Decision

1. **Two roles.** The migrator connects as the server's own role, owns the tables and creates `kungfood_app` (`PostgresRoles.AppRole`). The application connects as `kungfood_app`: not a superuser, no `BYPASSRLS`, owns no table, no access to `__EFMigrationsHistory`. The migration creates the role without a login and fails if a role of that name is already a superuser or bypasses RLS. After migrating, the migrator gives the role a login and the password it receives from the AppHost, and grants it the Wolverine schema. The AppHost declares the generated, persisted `kungfood-app-password` parameter and the `kungfood-app` connection string; the `api` resource gets that string as `ConnectionStrings:kungfood`, the migrator gets the password and the server's own connection string. Nothing is started by hand (hard rule 7).
2. **Forced policies.** `Households`, `HouseholdMembers`, `Eaters` and (from ADR 0014) `Invitations` have RLS enabled and forced, so even the table owner is subject to it. The policy `household_isolation` is `USING` and `WITH CHECK` on `Id` (`Households`) or `HouseholdId` equal to the setting `kungfood.household_id`. An unset or blank setting matches no row and accepts none. A superuser or `BYPASSRLS` role still bypasses; the dev server's role is a superuser, which is why the application must not use it.
3. **The household is set per transaction.** Each repository method that takes `householdId` runs through `KungFoodDbContext.InHouseholdAsync` (internal to the Postgres data source): it opens a transaction, or joins the one Wolverine opened, runs `set_config('kungfood.household_id', id, true)` and then the work. The setting is transaction-local, so it ends with the transaction and a pooled connection never carries it to the next user. Inside a joined transaction it is cleared again once the call succeeds. A repository method that forgets to scope sees nothing. The value comes from the `householdId` the port already receives; nothing above the data source knows about RLS.
4. **Roles and policies are in a migration** (`RowLevelSecurity`): the role, the two setting-reading functions, the policies, `ENABLE`/`FORCE`, and the grants (default privileges cover later tables in `public`).
5. **A guard.** `RowLevelSecurityGuard` in the integration tests fails when a table in `public` has no enabled and forced RLS with a policy and is not in its list of exemptions, and when a table with a `HouseholdId` column is exempt or not forced. A new household table without a policy fails the test run. Its list of exemptions carries the reasons below.

## Flows that work before or across households

| Flow | How it works under RLS |
|---|---|
| Registration creates the account, passkey and first household | `RegisterAsync` runs its save in the new household's scope, so the household and member inserts satisfy `WITH CHECK`. Accounts and passkeys have no policy. |
| `ResolveCaller` (`IsMemberAsync`) | The session household is the household the client named. It reads that household's member rows, which is the check. Setting it does not authorize anything; the membership answer does. |
| Listing an account's households (`ForAccountAsync`) | A second setting, `kungfood.account_id`, with the narrow `own_memberships_read` policy: `SELECT` only, on `HouseholdMembers` rows whose `AccountId` is that account. The repository reads the account's household ids that way, then reads each household and its members under that household's own scope. |
| Accepting an invitation | Added by [ADR 0014](0014-invitations.md): a narrow `SELECT` policy on the token hash finds the invitation, then the work runs in its household's scope. |
| Passkey lookups, sign-in, accounts | Not household data; no policy. |

## Tables with no policy

| Table | Reason |
|---|---|
| `Accounts` | An account exists before and across households. Sign-in and registration read it with no household. |
| `AccountPasskeys` | A sign-in finds a passkey by credential id before any household is known. |
| `AccountExternalLogins` | A person's Google (or other provider) identity belongs to an account, and a sign-in finds it by provider and subject before any household is known ([ADR 0015](0015-google-sign-in.md)). |
| `Foods`, `FoodNames` | The food catalogue: reference data shared by every household, loaded by the migrator from a checked-in file. The application role can read them and nothing else ([ADR 0044](0044-food-catalogue.md)). |
| `FoodSeedStates` | The migrator's record of which seed the catalogue and the search documents were built from. The application role has no access to it ([ADR 0044](0044-food-catalogue.md)). |
| `__EFMigrationsHistory` | EF Core's bookkeeping. The application role has no access to it. |
| Schema `wolverine` | Wolverine's inbox, outbox and node tables. They hold message envelopes, not household rows, and are granted to the application role by the migrator. |

## Costs accepted

1. Every repository call is wrapped in a transaction, and one extra statement sets the household. Calls are short and the setting statement is a single round trip.
2. A future data migration run by a non-superuser owner sees nothing in a forced table unless it sets the household first.
3. Joined to a Wolverine transaction, the household stays set until a later call sets it again or the transaction ends.

## Not chosen

1. **A session-level setting set when the connection opens and reset when it closes.** It relies on the reset running, or on Npgsql's reset on return to the pool, and a crash or a skipped reset would leak a household to the next user of the connection.
2. **An EF Core command interceptor that prefixes every command.** A command that carries two statements changes the result sets EF reads, and one that sends the setting separately outside a transaction would apply to one statement at most.
3. **A `SECURITY DEFINER` function to list an account's households.** It must be owned by a role that bypasses RLS, which is a second privileged role to manage. The own-memberships policy and a second read need none.
4. **Letting the application role bypass RLS for the cross-household flows.** That removes the protection.
5. **RLS on `Accounts` and `AccountPasskeys`.** A household key would not fit: they are read before one exists.
