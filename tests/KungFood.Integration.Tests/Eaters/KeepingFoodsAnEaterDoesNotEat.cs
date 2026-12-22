using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Eaters;

/// <summary>Storing the foods an eater does not eat.</summary>
public class KeepingFoodsAnEaterDoesNotEat
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static EaterFoodExclusion CreateAllergy(string food) =>
        new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion CreateAvoidedFood(string food) =>
        new(food, FoodExclusionKind.Avoids);

    private async Task<Eater> AddRobin(RegisteredAccount sam) =>
        (await App.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;

    [Test]
    public async Task A_new_eater_does_not_avoid_any_food()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var robin = await AddRobin(sam);

        await Assert.That(robin.FoodExclusions).IsEmpty();
    }

    [Test]
    public async Task A_list_of_foods_is_kept_with_each_kind_and_the_catalogue_s_name_of_the_food()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = await AddRobin(sam);

        var set = await App.Send<Result<Eater>>(
            new SetEaterFoods(
                sam.Caller,
                robin.Id,
                [CreateAllergy("peanut"), CreateAvoidedFood("green-onion")]
            )
        );
        var read = await App.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));
        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));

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
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = await AddRobin(sam);
        await App.Send<Result<Eater>>(
            new SetEaterFoods(
                sam.Caller,
                robin.Id,
                [CreateAllergy("peanut"), CreateAvoidedFood("mushroom")]
            )
        );

        var changed = await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [CreateAvoidedFood("peanut")])
        );
        var cleared = await App.Send<Result<Eater>>(new SetEaterFoods(sam.Caller, robin.Id, []));

        await Assert
            .That(changed.Value.FoodExclusions.Select(f => (f.FoodId, f.Kind)))
            .IsEquivalentTo([("peanut", FoodExclusionKind.Avoids)]);
        await Assert.That(cleared.Value.FoodExclusions).IsEmpty();
    }

    [Test]
    public async Task A_member_can_have_a_list_and_it_survives_a_change_to_their_flags()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, sam.AccountId, [CreateAllergy("peanut")])
        );
        var updated = await App.Send<Result<Eater>>(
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
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = await AddRobin(sam);
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [CreateAllergy("peanut")])
        );

        var updated = await App.Send<Result<Eater>>(
            new UpdateEater(sam.Caller, robin.Id, "Robyn", [DietaryFlag.NutFree])
        );

        await Assert
            .That(updated.Value.FoodExclusions.Select(f => f.FoodId))
            .IsEquivalentTo(["peanut"]);
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_is_refused_and_nothing_changes()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = await AddRobin(sam);
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [CreateAllergy("peanut")])
        );

        var refused = await App.Send<Result<Eater>>(
            new SetEaterFoods(
                sam.Caller,
                robin.Id,
                [CreateAvoidedFood("mushroom"), CreateAvoidedFood("not-a-food")]
            )
        );
        var read = await App.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        var error = refused.Errors.OfType<EaterFoodsInvalid>().Single();
        await Assert.That(error.Problem).IsEqualTo(EaterFoodsProblem.UnknownFood);
        await Assert.That(error.FoodId).IsEqualTo("not-a-food");
        await Assert
            .That(read.Value.FoodExclusions.Select(f => f.FoodId))
            .IsEquivalentTo(["peanut"]);
    }

    [Test]
    public async Task Fifty_foods_are_kept()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = await AddRobin(sam);
        var ids = FoodSeed.Foods.Select(f => f.Id).Take(EaterFoodRules.MaxPerEater);

        var fifty = await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [.. ids.Select(CreateAvoidedFood)])
        );
        var read = await App.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(fifty.Value.FoodExclusions.Count).IsEqualTo(50);
        await Assert.That(read.Value.FoodExclusions.Count).IsEqualTo(50);
    }

    [Test]
    public async Task An_eater_who_is_not_in_the_household_is_refused_the_same_as_another_household_s()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var robin = await AddRobin(sam);

        var theirs = await App.Send<Result<Eater>>(
            new SetEaterFoods(alex.Caller, robin.Id, [CreateAllergy("peanut")])
        );
        var missing = await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, Guid.NewGuid(), [CreateAllergy("peanut")])
        );
        var kept = await App.Send<Result<Eater>>(new GetEater(sam.Caller, robin.Id));

        await Assert.That(theirs.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchEater>()).IsTrue();
        await Assert.That(kept.Value.FoodExclusions).IsEmpty();
    }

    [Test]
    public async Task Another_household_never_sees_the_list()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var robin = await AddRobin(sam);
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [CreateAllergy("peanut")])
        );
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, sam.AccountId, [CreateAllergy("mushroom")])
        );

        var alexSees = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(alex.Caller));

        await Assert.That(alexSees.Value.SelectMany(e => e.FoodExclusions)).IsEmpty();
    }

    [Test]
    public async Task An_eater_who_is_removed_takes_the_list_with_them()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var robin = await AddRobin(sam);
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam.Caller, robin.Id, [CreateAllergy("peanut")])
        );

        await App.Send<Result>(new RemoveEater(sam.Caller, robin.Id));
        var listed = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(sam.Caller));
        var again = await App.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []));

        await Assert.That(listed.Value.SelectMany(e => e.FoodExclusions)).IsEmpty();
        await Assert.That(again.Value.FoodExclusions).IsEmpty();
    }
}
