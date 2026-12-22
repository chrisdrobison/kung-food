# KungFood.Testing

A library of port contracts and fixtures, shared by Specs, Imaging and Integration tests. It has no tests of its own to run.

## References

`Repositories`, `Domain` and `Kitchen` only (`The_shared_test_library_references_only_ports_and_the_domain`, `DependencyRules`). It cannot name an adapter or a use case.

## Rules

1. A contract is an abstract class holding the tests every implementation of a port must pass (`BlobStoreContract`). The real adapter passes it in Integration. `ImageProcessorContract` is the one contract run outside it: its adapter needs no infrastructure, so it runs in `KungFood.Imaging.Tests`. It cannot name a decoder, so the subclass supplies one (`Decode`) and the contract compares pictures through `Raster`.
2. No fake of our own ports lives here: the repository fakes are gone (issue 275), and a use case runs on real Postgres ([tests README](../README.md#one-home-per-behaviour)). What a test cannot run for real is scripted in `Integration.Tests/UseCases/` or `KungFood.StandIns`.

## Contracts

Three more ports have a contract, issue 238: `CookLogRepositoryContract`, `ShoppingListRepositoryContract` and `WeekPlanRepositoryContract`. The cookbook port has neither contract nor fake since issue 245: its behaviour is tested on Postgres ([tests README](../README.md#one-home-per-behaviour)). Each is run in Integration against the Postgres adapter (`Postgres<Port>Contract`, in `HouseholdsApart/`, over `ContractHost`); `ModelUsageRepositoryContract` too, and `BlobStoreContract` against the blob store. No contract has an in-memory run any more. A contract keeps times to whole seconds and states list order, household scope and the version rules; row-level security itself stays in the `*UnderRowLevelSecurity` tests.

## Where things go

One contract per port with an adapter that needs one, in the project root. `ImageFixtures` reads the photos in `tests/fixtures/images`; `HostileImages` builds bomb-like inputs at run time. `DocumentFixtures` builds invented recipe PDFs and Word files, and hostile ones, at run time. `Pictures.Png(width, height)` makes a grey PNG whose bytes no other call makes, so a test can own a picture.

## Run

Through the tiers that use it: `./build.ps1 Test-Specs`, `./build.ps1 Test-Imaging` and `./build.ps1 Test-Integration`. A test that needs the food catalogue as the migrator loads it takes `FoodSeed.BuildCatalogue()` from the domain ([ADR 0044](../../doc/decisions/0044-food-catalogue.md)).
