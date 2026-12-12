# KungFood.Testing

A library of in-memory fakes and port contracts, shared by Specs, Web host, Imaging and Integration tests. It has no tests of its own to run.

## References

`Repositories`, `Domain` and `Kitchen` only (`The_shared_test_library_references_only_ports_and_the_domain`, `DependencyRules`). It cannot name an adapter or a use case.

## Rules

1. A contract is an abstract class holding the tests every implementation of a port must pass (`BlobStoreContract`). The fake passes it in Specs and the real adapter passes it in Integration. `ImageProcessorContract` has no fake: its adapter needs no infrastructure, so it runs in `KungFood.Imaging.Tests`. It cannot name a decoder, so the subclass supplies one (`Decode`) and the contract compares pictures through `Raster`.
2. A fake is a small working implementation of one port, in memory (`InMemoryBlobStore`, `InMemoryRecipePhotoRepository`, `InMemoryModelUsageRepository`, whose contract `ModelUsageRepositoryContract` the Postgres adapter also passes in Integration). Do not assert how it was called.
3. Every fake of a repository port lives here, one per port, named `InMemory<Port>`; an architecture test fails one anywhere else (`Repository_fakes_live_in_KungFood_Testing`). A test that needs a particular world uses the fake's setup methods (`InMemoryHouseholdRepository.Add`, `Join`, `Leave`; `InMemoryEaterRepository.Add`; `InMemoryAccountRepository.Add`), not a new class. Where the Postgres adapter and a fake could differ, the fake follows the adapter.
4. `InMemoryHouseholdRepository.WhereEveryHouseholdExists()` is the one deliberate departure from an adapter: every id is a household and every account a member until it leaves. It is for API host tests whose subject is not membership.

## Contracts

Four more ports have a contract, issue 238: `CookbookRepositoryContract`, `CookLogRepositoryContract`, `ShoppingListRepositoryContract` and `WeekPlanRepositoryContract`. Each is run in Specs against the fake (`InMemory<Port>Contract`, in the folder of its slice) and in Integration against the Postgres adapter (`Postgres<Port>Contract`, in `RowLevelSecurity/`, over `ContractHost`). The two that refer to recipes ask the subclass to make and remove a recipe, so the fake reads through the same recipe repository the cascade needs. A contract keeps times to whole seconds and states list order, household scope and the version rules; row-level security itself stays in the `*UnderRowLevelSecurity` tests.

## Where things go

One contract and one fake per port with an adapter, in the project root. `ImageFixtures` reads the photos in `tests/fixtures/images`; `HostileImages` builds bomb-like inputs at run time. `DocumentFixtures` builds invented recipe PDFs and Word files, and hostile ones, at run time.

## Run

Through the tiers that use it: `./build.ps1 Test-Specs`, `./build.ps1 Test-Web`, `./build.ps1 Test-Imaging` and `./build.ps1 Test-Integration`.

`RecipeSearchApproximation` is the substring search the in-memory recipe repositories answer `SearchAsync` with. It is an honest approximation, not a model of Postgres: no typo tolerance and no stemming.

`InMemoryFoodCatalogue` is the `IFoodCatalogue` over the same seed the migrator loads; `RecipeSearchApproximation` also matches a line whose food is the food of the query ([ADR 0044](../../doc/decisions/0044-food-catalogue.md)).
