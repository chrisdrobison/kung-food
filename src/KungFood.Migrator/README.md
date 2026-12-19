# KungFood.Migrator

A console app that applies pending EF Core migrations, creates Wolverine's message tables in the `wolverine` schema, and exits. The AppHost runs it once Postgres is ready, and the API waits for it to finish.

## References

`KungFood.DataSources.Postgres` and `KungFood.ServiceDefaults` (`DependencyRules`).

## Rules

1. Nothing creates a schema by hand or at request time. The API fails to start if Wolverine's tables are missing.
2. Running it again on an up-to-date database applies nothing (`Running_the_migrator_again_on_an_up_to_date_database_applies_nothing_and_succeeds`, `KungFood.Integration.Tests`).

## `grant-admin`

`KungFood.Migrator grant-admin ana@example.com` (with Compose: `docker compose run --rm migrator grant-admin ana@example.com`) finds the account by email ignoring case and makes it an instance admin with no granter ([ADR 0134](../../doc/decisions/0134-instance-admin.md)). It prints `ana@example.com is now an instance admin.`, or `ana@example.com is already an instance admin.` (exit 0), or `No account uses ana@example.com.` (exit 1), and runs no migration. Database access is the proof of authority. Tested in `KungFood.Integration.Tests/Admin`.

## Upgrading a database made by Wolverine 6

Take a backup, stop the API, run the Migrator, start the new API. Nothing else: the Migrator's `SetupResources` adds Wolverine 7's tables and columns (two deduplication tables, `timestamp` on the inbox and outbox, `group_id`, `load_factor`, `saga_id`, `tag` and `expires` on dead letters) and keeps every row, and `GrantMessageStoreAccessAsync` gives the application role the new tables. The API never changes the schema, so run the Migrator before the new API starts. Checked once on 2026-12-13 by taking a database made by 6.67.1 through the 7.1.1 Migrator ([ADR 0001](../../doc/decisions/0001-wolverine-for-messaging.md)). There is no way back but the backup. Do not run 6.x and 7.x nodes against one store.

## Where things go

The migrations are in `src/DataSources/KungFood.DataSources.Postgres/Migrations/`, not here. To add one, see [CLAUDE.md](../../CLAUDE.md#commands).

## Tests

```
./build.ps1 Test-Integration
```

It needs Docker.

After the migrations it loads the food catalogue from the checked-in seed (an upsert, safe every run) and, when the seed or the matcher changed, rebuilds the search documents' food names ([ADR 0044](../../doc/decisions/0044-food-catalogue.md)).
