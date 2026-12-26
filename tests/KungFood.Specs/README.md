# Specs

The tests of the domain's pure rules. A spec calls the public API of `KungFood.Domain` (and the Kitchen it builds on) directly: no host, no bus, no fakes. It needs no Docker, no database and no network, and the whole project runs in a couple of seconds.

Run it with `./build.ps1 Test-Specs`. The other tiers are `Test-Architecture` and, with Docker, `Test-Integration`; `./build.ps1 Test-Fast` runs every tier that needs no Docker.

Everything is in `Rules/<Slice>/`, one folder per slice (`Rules/Cookbooks/CookbookNames.cs`). Use cases, which send a command or query through the bus over stored data, are tested on Postgres in `KungFood.Integration.Tests` ([tests README](../README.md#one-home-per-behaviour)); the HTTP edge in `KungFood.Web.Tests`.

## Writing one

1. Name it as behaviour: `An_update_with_a_bad_name_changes_nothing`.
2. Call the domain's public API and assert on what it returns. A rule that takes the food catalogue uses `FoodSeed.BuildCatalogue()`, the seed the migrator loads.
3. Write the failing test first, and test each behaviour once.

A fixture file a rule reads is linked into the output in `KungFood.Specs.csproj` (`Rules/Foods/ingredient-foods.tsv`, invented food texts with the expected food or `-`, that must match at least 85 percent of the texts with a food and none to a wrong food, [ADR 0044](../../doc/decisions/0044-food-catalogue.md)).

## Do not

1. Do not mock internals or assert which methods were called, in what order, or how often. A refactor that keeps behaviour must break no spec.
2. Do not test private methods.
3. Do not start a host or a bus, or reference a data source, EF Core, Npgsql or Aspire. An architecture test fails the build if you do. The project references only `KungFood.Domain`, `KungFood.Testing` (for the document fixtures) and `KungFood.Application`, for the spec that a message does not print a secret.
