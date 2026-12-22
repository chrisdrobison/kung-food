using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Eaters;

public class NamingEaterFoods
{
    [Test]
    public async Task Allergies_come_first_then_the_rest_by_the_catalogues_name_ignoring_case()
    {
        var catalogue = FoodSeed.BuildCatalogue();

        var named = EaterFoodRules.NameFoods(
            [
                new EaterFoodExclusion("green-onion", FoodExclusionKind.Avoids),
                new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy),
                new EaterFoodExclusion("lemon", FoodExclusionKind.Avoids),
            ],
            catalogue
        );

        await Assert
            .That(named.Select(f => (f.FoodId, f.FoodName)))
            .IsEquivalentTo(
                [("peanut", "Peanut"), ("green-onion", "Green onion"), ("lemon", "Lemon")],
                CollectionOrdering.Matching
            );
    }
}
