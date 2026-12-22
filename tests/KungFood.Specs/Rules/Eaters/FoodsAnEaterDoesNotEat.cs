using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;

namespace KungFood.Specs.Rules.Eaters;

public class FoodsAnEaterDoesNotEat
{
    private static readonly FoodCatalogue Catalogue = FoodSeed.BuildCatalogue();

    private static EaterFoodExclusion CreateAllergy(string food) =>
        new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion CreateAvoidedFood(string food) =>
        new(food, FoodExclusionKind.Avoids);

    [Test]
    public async Task A_list_of_known_foods_each_named_once_has_no_fault()
    {
        await Assert
            .That(
                EaterFoodRules.FindFault(
                    [CreateAllergy("peanut"), CreateAvoidedFood("green-onion")],
                    Catalogue
                )
            )
            .IsNull();
        await Assert.That(EaterFoodRules.FindFault([], Catalogue)).IsNull();
    }

    [Test]
    public async Task A_food_the_catalogue_does_not_know_is_a_fault_and_names_the_food()
    {
        var fault = EaterFoodRules.FindFault(
            [CreateAvoidedFood("mushroom"), CreateAvoidedFood("not-a-food")],
            Catalogue
        );

        await Assert.That(fault!.Problem).IsEqualTo(EaterFoodsProblem.UnknownFood);
        await Assert.That(fault.FoodId).IsEqualTo("not-a-food");
    }

    [Test]
    public async Task A_food_named_twice_is_a_fault_even_with_two_kinds()
    {
        var fault = EaterFoodRules.FindFault(
            [CreateAllergy("peanut"), CreateAvoidedFood("peanut")],
            Catalogue
        );

        await Assert.That(fault!.Problem).IsEqualTo(EaterFoodsProblem.FoodRepeated);
        await Assert.That(fault.FoodId).IsEqualTo("peanut");
    }

    [Test]
    public async Task Fifty_foods_are_allowed_and_a_fifty_first_is_a_fault()
    {
        var ids = Catalogue.Foods.Select(f => f.Id).Take(EaterFoodRules.MaxPerEater + 1).ToList();

        var fifty = EaterFoodRules.FindFault(
            [.. ids.Take(EaterFoodRules.MaxPerEater).Select(CreateAvoidedFood)],
            Catalogue
        );
        var fiftyOne = EaterFoodRules.FindFault([.. ids.Select(CreateAvoidedFood)], Catalogue);
        await Assert.That(fifty).IsNull();
        await Assert.That(fiftyOne!.Problem).IsEqualTo(EaterFoodsProblem.TooMany);
    }
}
