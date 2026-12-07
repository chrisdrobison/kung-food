# KungFood.Testing

A library of in-memory fakes and port contracts, shared by Specs and Integration tests. It has no tests of its own to run.

## References

`Repositories`, `Domain` and `Kitchen` only (`The_shared_test_library_references_only_ports_and_the_domain`, `DependencyRules`). It cannot name an adapter or a use case.

## Rules

1. A contract is an abstract class holding the tests every implementation of a port must pass (`BlobStoreContract`). The fake passes it in Specs and the real adapter passes it in Integration.
2. A fake is a small working implementation of one port, in memory (`InMemoryBlobStore`). Do not assert how it was called.

## Where things go

One contract and one fake per port with an adapter, in the project root.

## Run

Through the projects that use it:

```
dotnet test --project tests/KungFood.Specs
dotnet test --project tests/KungFood.Integration.Tests
```
