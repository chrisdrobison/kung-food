# KungFood.Migrator

A console app that applies pending EF Core migrations, creates Wolverine's message tables in the `wolverine` schema, and exits. The AppHost runs it once Postgres is ready, and the API waits for it to finish.

## References

`KungFood.DataSources.Postgres` and `KungFood.ServiceDefaults` (`DependencyRules`).

## Rules

1. Nothing creates a schema by hand or at request time. The API fails to start if Wolverine's tables are missing.
2. Running it again on an up-to-date database applies nothing (`Running_the_migrator_again_on_an_up_to_date_database_applies_nothing_and_succeeds`, `KungFood.Integration.Tests`).

## Where things go

The migrations are in `src/DataSources/KungFood.DataSources.Postgres/Migrations/`, not here. To add one, see [CLAUDE.md](../../CLAUDE.md#commands).

## Tests

```
dotnet test --project tests/KungFood.Integration.Tests
```

It needs Docker.

After the migrations it loads the food catalogue from the checked-in seed (an upsert, safe every run) and, when the seed or the matcher changed, rebuilds the search documents' food names ([ADR 0044](../../doc/decisions/0044-food-catalogue.md)).
