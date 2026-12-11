using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Domain.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Eaters;

public class KeepingFoodsAnEaterDoesNotEat
{
    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion Avoids(string food) => new(food, FoodExclusionKind.Avoids);

    private static async Task<Eater> AddRobin(SpecSystem system, SignedUpAccount sam) =>
        (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;

    [Test]
    public async Task A_new_eater_does_not_avoid_any_food()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var robin = await AddRobin(system, sam);

        await Assert.That(robin.FoodExclusions).IsEmpty();
    }

    [Test]
    public async Task A_list_of_foods_is_kept_with_each_kind_and_the_catalogue_s_name_of_the_food()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddRobin(system, sam);

        var set = await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Allergy("peanut"), Avoids("green-onion")])
        );
        var read = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));
        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

        await Assert.That(set.IsSuccess).IsTrue();
        await Assert
            .That(read.Value.FoodExclusions.Select(f => (f.FoodId, f.Kind)))
            .IsEquivalentTo([
                ("peanut", FoodExclusionKind.Allergy),
                ("green-onion", FoodExclusionKind.Avoids),
            ]);
        await Assert
            .That(read.Value.FoodExclusions.Select(f => f.FoodName))
            .IsEquivalentTo(["Peanut", "Green onion"]);
        await Assert
            .That(listed.Value.Single(e => e.Id == robin.Id).FoodExclusions.Count)
            .IsEqualTo(2);
    }

    [Test]
    public async Task Setting_the_list_again_replaces_it_and_an_empty_list_clears_it()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddRobin(system, sam);
        await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Allergy("peanut"), Avoids("mushroom")])
        );

        var changed = await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Avoids("peanut")])
        );
        var cleared = await system.Send<Result<Eater>>(new SetEaterFoods(sam.Caller, robin.Id, []));

        await Assert
            .That(changed.Value.FoodExclusions.Select(f => (f.FoodId, f.Kind)))
            .IsEquivalentTo([("peanut", FoodExclusionKind.Avoids)]);
        await Assert.That(cleared.Value.FoodExclusions).IsEmpty();
    }

    [Test]
    public async Task A_member_can_have_a_list_and_it_survives_a_change_to_their_flags()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, sam.AccountId, [Allergy("peanut")])
        );
        var updated = await system.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, sam.AccountId, "Sam", [DietaryFlag.Vegan])
        );

        await Assert
            .That(updated.Value.FoodExclusions.Select(f => f.FoodId))
            .IsEquivalentTo(["peanut"]);
        await Assert.That(updated.Value.DietaryFlags).IsEquivalentTo([DietaryFlag.Vegan]);
    }

    [Test]
    public async Task Changing_a_name_or_flags_keeps_the_list()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddRobin(system, sam);
        await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Allergy("peanut")])
        );

        var updated = await system.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, robin.Id, "Robyn", [DietaryFlag.NutFree])
        );

        await Assert
            .That(updated.Value.FoodExclusions.Select(f => f.FoodId))
            .IsEquivalentTo(["peanut"]);
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_is_refused_and_nothing_changes()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddRobin(system, sam);
        await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Allergy("peanut")])
        );

        var refused = await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Avoids("mushroom"), Avoids("not-a-food")])
        );
        var read = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        var error = refused.Errors.OfType<EaterFoodsInvalid>().Single();
        await Assert.That(error.Problem).IsEqualTo(EaterFoodsProblem.UnknownFood);
        await Assert.That(error.FoodId).IsEqualTo("not-a-food");
        await Assert
            .That(read.Value.FoodExclusions.Select(f => f.FoodId))
            .IsEquivalentTo(["peanut"]);
    }

    [Test]
    public async Task A_food_named_twice_is_refused_even_with_two_kinds()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddRobin(system, sam);

        var refused = await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Allergy("peanut"), Avoids("peanut")])
        );

        var error = refused.Errors.OfType<EaterFoodsInvalid>().Single();
        await Assert.That(error.Problem).IsEqualTo(EaterFoodsProblem.FoodRepeated);
        await Assert.That(error.FoodId).IsEqualTo("peanut");
    }

    [Test]
    public async Task Fifty_foods_are_kept_and_a_fifty_first_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddRobin(system, sam);
        var ids = KungFood
            .Testing.InMemoryFoodCatalogue.Seeded.Foods.Select(f => f.Id)
            .Take(EaterFoodRules.MaxPerEater + 1)
            .ToList();

        var fifty = await system.Send<Result<Eater>>(
            new SetEaterFoods(
                sam.Caller,
                robin.Id,
                [.. ids.Take(EaterFoodRules.MaxPerEater).Select(Avoids)]
            )
        );
        var fiftyOne = await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [.. ids.Select(Avoids)])
        );

        await Assert.That(fifty.Value.FoodExclusions.Count).IsEqualTo(50);
        await Assert
            .That(fiftyOne.Errors.OfType<EaterFoodsInvalid>().Single().Problem)
            .IsEqualTo(EaterFoodsProblem.TooMany);
    }

    [Test]
    public async Task An_eater_who_is_not_in_the_household_is_refused_the_same_as_another_household_s()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var robin = await AddRobin(system, sam);

        var theirs = await system.Send<Result<Eater>>(
            new SetEaterFoods(alex.Caller, robin.Id, [Allergy("peanut")])
        );
        var missing = await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, Guid.NewGuid(), [Allergy("peanut")])
        );
        var kept = await system.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(theirs.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(kept.Value.FoodExclusions).IsEmpty();
    }

    [Test]
    public async Task Another_household_never_sees_the_list()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var robin = await AddRobin(system, sam);
        await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Allergy("peanut")])
        );
        await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, sam.AccountId, [Allergy("mushroom")])
        );

        var alexSees = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(alex.Caller));

        await Assert.That(alexSees.Value.SelectMany(e => e.FoodExclusions)).IsEmpty();
    }

    [Test]
    public async Task An_eater_who_is_removed_takes_the_list_with_them()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddRobin(system, sam);
        await system.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [Allergy("peanut")])
        );

        await system.Send<Result>(new RemoveEater(sam.Caller, robin.Id));
        var listed = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));
        var again = await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []));

        await Assert.That(listed.Value.SelectMany(e => e.FoodExclusions)).IsEmpty();
        await Assert.That(again.Value.FoodExclusions).IsEmpty();
    }
}
