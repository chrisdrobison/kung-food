using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Foods;

public class TheFoodNutrients
{
    private static readonly IReadOnlySet<string> Ids = new HashSet<string> { "flour", "egg" };

    [Test]
    public async Task Every_USDA_mapped_food_has_calories_fat_protein_carbohydrate_and_sodium_and_an_unmapped_food_has_none()
    {
        var mapped = FoodSeed.Foods.Where(f => f.FdcId is not null).ToList();

        await Assert.That(mapped.Count).IsGreaterThanOrEqualTo(200);
        await Assert
            .That(
                mapped.Where(f =>
                    f.Nutrients is not { Calories: not null, Fat: not null, Protein: not null }
                    || f.Nutrients is not { Carbohydrate: not null, Sodium: not null }
                )
            )
            .IsEmpty();
        await Assert
            .That(FoodSeed.Foods.Where(f => f.FdcId is null && f.Nutrients is not null))
            .IsEmpty();
    }

    [Test]
    public async Task Flour_holds_what_the_checked_in_file_says_exactly()
    {
        var flour = FoodSeed.Foods.Single(f => f.Id == "flour").Nutrients!;

        await Assert.That(flour.Calories).IsEqualTo(ExactDecimal.Parse("364"));
        await Assert.That(flour.Fat).IsEqualTo(ExactDecimal.Parse("0.98"));
    }

    [Test]
    public async Task A_nutrient_the_file_leaves_out_is_unknown_not_zero()
    {
        var parsed = FoodSeed.NutrientsFrom(
            """{"foods": [{"id": "egg", "nutrients": {"calories": "143", "sodium": "0"}}]}""",
            Ids
        );

        await Assert.That(parsed["egg"].Calories).IsEqualTo(ExactDecimal.Parse("143"));
        await Assert.That(parsed["egg"].Sodium).IsEqualTo(Rational.Zero);
        await Assert.That(parsed["egg"].Sugars).IsNull();
    }

    [Test]
    public async Task A_food_that_is_not_in_the_seed_is_refused()
    {
        await Assert
            .That(() =>
                FoodSeed.NutrientsFrom(
                    """{"foods": [{"id": "dragon", "nutrients": {"calories": "1"}}]}""",
                    Ids
                )
            )
            .Throws<InvalidOperationException>();
    }

    [Test]
    [Arguments("-1")]
    [Arguments("1e3")]
    [Arguments("")]
    [Arguments("abc")]
    public async Task A_number_that_is_not_a_plain_non_negative_decimal_is_refused(string amount)
    {
        await Assert
            .That(() =>
                FoodSeed.NutrientsFrom(
                    """{"foods": [{"id": "egg", "nutrients": {"fat": "AMOUNT"}}]}""".Replace(
                        "AMOUNT",
                        amount
                    ),
                    Ids
                )
            )
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_nutrient_that_is_not_one_of_the_eight_is_refused()
    {
        await Assert
            .That(() =>
                FoodSeed.NutrientsFrom(
                    """{"foods": [{"id": "egg", "nutrients": {"calcium": "50"}}]}""",
                    Ids
                )
            )
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task The_seed_hash_changes_when_a_food_s_nutrient_does()
    {
        var egg = FoodSeed.Foods.Single(f => f.Id == "egg");
        var changed = egg with
        {
            Nutrients = egg.Nutrients! with { Calories = egg.Nutrients.Calories!.Value + 1 },
        };

        await Assert.That(FoodSeed.Hash([changed])).IsNotEqualTo(FoodSeed.Hash([egg]));
        await Assert.That(FoodSeed.Hash([egg])).IsEqualTo(FoodSeed.Hash([egg]));
    }
}
