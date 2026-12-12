# Specs

A spec sends a command or query through the real Wolverine bus to the real handler, with in-memory fakes in place of ports. It needs no Docker, no database and no network, and the whole project runs in a couple of seconds.

Run it with `./build.ps1 Test-Specs`. The other tiers are `Test-Architecture` and, with Docker, `Test-Integration`; `./build.ps1 Test-Fast` runs every tier that needs no Docker.

`Rules/<Slice>/` holds the tests of pure rules: they call `KungFood.Domain` directly, with no system (`Rules/Cookbooks/CookbookNames.cs`). A migrated slice has only those here; its use cases are tested on Postgres ([tests README](../README.md#one-home-per-behaviour)).

## Writing one

1. Name it as behaviour: `An_update_with_a_bad_name_changes_nothing`.
2. Start a `SpecSystem` per spec with the fakes it needs: `SpecSystem.StartAsync(services => ...)`. It calls `AddKungFoodInteractors`, so every handler in `KungFood.Interactors` is discovered. Most specs need accounts, households, eaters and recipes together, so they start the system through `AccountsAndHouseholds.StartAsync()`, which registers every in-memory fake and a `FakeClock` the spec can move.
3. Send the command with `system.Send<TResult>(command)`.
4. Assert on the returned result and on what a later query returns. Reach into a fake through its public surface only when no query shows the fact (`system.Fake<InMemoryAccessTokenRepository>().StoredHashes`).

A real spec, from `Eaters/ChangingEaters.cs`:

```csharp
[Test]
public async Task An_update_with_a_bad_name_changes_nothing()
{
    await using var system = await AccountsAndHouseholds.StartAsync();
    var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
    var robin = (
        await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", [DietaryFlag.NutFree]))
    ).Value;

    var refused = await system.Send<Result<Eater>>(new UpdateEater(sam.Caller, robin.Id, " ", []));
    var read = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

    await Assert.That(refused.HasError<EaterNameMissing>()).IsTrue();
    await Assert.That(read.Value.Name).IsEqualTo("Robin");
}
```

A fake is a small working implementation of one port (an interface in `KungFood.Repositories`), in memory. Write it once and reuse it. `Eaters/InMemoryEaterRepository.cs` implements `IEaterRepository` over a `List<(Guid HouseholdId, Eater Eater)>`: `ListAsync`, `FindAsync` and `RemoveAsync` filter by household as the real adapter does, and `SaveAsync` replaces an eater with the same id. Register a new fake in `AccountsAndHouseholds.Register`.

## Do not

1. Do not mock internals or assert which methods were called, in what order, or how often. A refactor that keeps behaviour must break no spec.
2. Do not call handlers or private code directly. Go through the bus.
3. Do not reference a data source, EF Core, Npgsql or Aspire. An architecture test fails the build if you do. Adapter behaviour belongs in `KungFood.Integration.Tests`.

## The pattern

A slice has one handler class. Its commands and queries are one record per file, and its handler is a single `[WolverineHandler] public static class <Slice>Handlers` with one `Handle` overload per message. In the product the records live in `KungFood.Application/<Slice>/` and the class in `KungFood.Interactors/<Slice>/<Slice>Handlers.cs`. Do not write a class per message: an architecture test fails a handler that is not named `<Slice>Handlers`, lacks `[WolverineHandler]`, or lives in `src/` outside `KungFood.Interactors`.

`RecipePhotos/` specs the photo slice ([ADR 0033](../../doc/decisions/0033-recipe-photos.md)): adding, replacing and removing, the variant job and its retries and failures (`FailingBlobStore`), the photo on a recipe and its list item, deleting a recipe, and that another household can neither add, read, replace nor remove. `FakeImageProcessor` stands in for the processor.

`Recipes/SearchingRecipes.cs` specs the search through the bus against the in-memory approximation: title, ingredient, note and step matches, the `match` kind and snippet, household scope, blank and too-long searches, a changed and a deleted recipe. Typo and stemming behaviour is not here ([ADR 0037](../../doc/decisions/0037-recipe-search.md)).

`Foods/` tests the food catalogue: the matcher, the seed, and a coverage fixture (`ingredient-foods.tsv`, invented food texts with the expected food or `-`) that must match at least 85 percent of the texts with a food and none to a wrong food ([ADR 0044](../../doc/decisions/0044-food-catalogue.md)).
