using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Testing;

namespace KungFood.Specs.Rules.Eaters;

public class FoodsAnEaterDoesNotEat
{
    private static readonly FoodCatalogue Catalogue = InMemoryFoodCatalogue.Seeded;

    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion Avoids(string food) => new(food, FoodExclusionKind.Avoids);

    [Test]
    public async Task A_list_of_known_foods_each_named_once_has_no_fault()
    {
        await Assert
            .That(EaterFoodRules.FaultIn([Allergy("peanut"), Avoids("green-onion")], Catalogue))
            .IsNull();
        await Assert.That(EaterFoodRules.FaultIn([], Catalogue)).IsNull();
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_is_a_fault_and_names_the_food()
    {
        var fault = EaterFoodRules.FaultIn([Avoids("mushroom"), Avoids("not-a-food")], Catalogue);

        await Assert.That(fault!.Problem).IsEqualTo(EaterFoodsProblem.UnknownFood);
        await Assert.That(fault.FoodId).IsEqualTo("not-a-food");
    }

    [Test]
    public async Task A_food_named_twice_is_a_fault_even_with_two_kinds()
    {
        var fault = EaterFoodRules.FaultIn([Allergy("peanut"), Avoids("peanut")], Catalogue);

        await Assert.That(fault!.Problem).IsEqualTo(EaterFoodsProblem.FoodRepeated);
        await Assert.That(fault.FoodId).IsEqualTo("peanut");
    }

    [Test]
    public async Task Fifty_foods_are_allowed_and_a_fifty_first_is_a_fault()
    {
        var ids = Catalogue.Foods.Select(f => f.Id).Take(EaterFoodRules.MaxPerEater + 1).ToList();

        var fifty = EaterFoodRules.FaultIn(
            [.. ids.Take(EaterFoodRules.MaxPerEater).Select(Avoids)],
            Catalogue
        );
        var fiftyOne = EaterFoodRules.FaultIn([.. ids.Select(Avoids)], Catalogue);
        await Assert.That(fifty).IsNull();
        await Assert.That(fiftyOne!.Problem).IsEqualTo(EaterFoodsProblem.TooMany);
    }
}
