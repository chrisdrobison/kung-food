using System.Text.RegularExpressions;
using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Foods;

public partial class TheFoodSeed
{
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex MatchSlug();

    [Test]
    public async Task It_holds_at_least_three_hundred_foods_with_other_names()
    {
        var foods = FoodSeed.Foods;

        await Assert.That(foods.Count).IsGreaterThanOrEqualTo(300);
        await Assert.That(foods.Sum(f => f.OtherNames.Count)).IsGreaterThan(foods.Count);
    }

    [Test]
    public async Task Every_food_has_a_slug_id_a_name_and_a_category_and_aisle_from_the_fixed_lists()
    {
        var foods = FoodSeed.Foods;

        await Assert.That(foods.Where(f => !MatchSlug().IsMatch(f.Id))).IsEmpty();
        await Assert.That(foods.Where(f => string.IsNullOrWhiteSpace(f.Name))).IsEmpty();
        await Assert.That(foods.Select(f => f.Id).Distinct().Count()).IsEqualTo(foods.Count);
        await Assert
            .That(foods.Where(f => !Enum.IsDefined(f.Category) || !Enum.IsDefined(f.Aisle)))
            .IsEmpty();
        await Assert
            .That(foods.SelectMany(f => f.OtherNames).Where(string.IsNullOrWhiteSpace))
            .IsEmpty();
    }

    [Test]
    public async Task Seasonings_scale_sublinearly_things_you_cannot_split_in_whole_numbers_and_the_rest_linearly()
    {
        var foods = FoodSeed.Foods;
        ScaleMode GetScaleMode(string id) => foods.Single(f => f.Id == id).ScaleMode;

        await Assert.That(foods.Where(f => !Enum.IsDefined(f.ScaleMode))).IsEmpty();
        await Assert.That(GetScaleMode("salt")).IsEqualTo(ScaleMode.Sublinear);
        await Assert.That(GetScaleMode("cayenne-pepper")).IsEqualTo(ScaleMode.Sublinear);
        await Assert.That(GetScaleMode("hot-sauce")).IsEqualTo(ScaleMode.Sublinear);
        await Assert.That(GetScaleMode("egg")).IsEqualTo(ScaleMode.Discrete);
        await Assert.That(GetScaleMode("bay-leaf")).IsEqualTo(ScaleMode.Discrete);
        await Assert.That(GetScaleMode("cinnamon-stick")).IsEqualTo(ScaleMode.Discrete);
        await Assert.That(GetScaleMode("onion")).IsEqualTo(ScaleMode.Linear);
        await Assert
            .That(
                foods.Where(f =>
                    f.Category == FoodCategory.Spice && f.ScaleMode == ScaleMode.Linear
                )
            )
            .IsEmpty();
    }

    [Test]
    public async Task No_two_foods_share_a_name_so_a_name_is_never_ambiguous()
    {
        await Assert.That(() => FoodSeed.BuildCatalogue()).ThrowsNothing();
    }

    [Test]
    public async Task At_least_two_hundred_foods_are_mapped_to_USDA_and_carry_portions()
    {
        var mapped = FoodSeed.Foods.Where(f => f.FdcId is not null).ToList();

        await Assert.That(mapped.Count).IsGreaterThanOrEqualTo(200);
        await Assert.That(mapped.Count(f => f.Portions.Count > 0)).IsGreaterThanOrEqualTo(200);
        await Assert
            .That(FoodSeed.Foods.Where(f => f.FdcId is null && f.Portions.Count > 0))
            .IsEmpty();
    }

    [Test]
    public async Task Every_portion_uses_a_measure_and_a_preparation_from_the_fixed_lists_and_a_positive_exact_weight()
    {
        var portions = FoodSeed.Foods.SelectMany(f => f.Portions).ToList();

        await Assert.That(portions.Where(p => !PortionMeasures.All.Contains(p.Measure))).IsEmpty();
        await Assert
            .That(
                portions.Where(p =>
                    p.Preparation is not null && !PortionPreparations.All.Contains(p.Preparation)
                )
            )
            .IsEmpty();
        await Assert.That(portions.Where(p => p.Amount.Sign <= 0 || p.Grams.Sign <= 0)).IsEmpty();
        await Assert.That(portions.Where(p => p.Source != PortionSource.Usda)).IsEmpty();
    }

    [Test]
    public async Task A_food_has_one_portion_for_each_measure_and_preparation()
    {
        var repeated = FoodSeed
            .Foods.SelectMany(f =>
                f.Portions.GroupBy(p => (p.Measure, p.Preparation))
                    .Where(g => g.Count() > 1)
                    .Select(g => $"{f.Id} {g.Key}")
            )
            .ToList();

        await Assert.That(repeated).IsEmpty();
    }

    [Test]
    public async Task The_portions_the_issue_names_are_in_it_with_the_weights_USDA_gives()
    {
        var catalogue = FoodSeed.BuildCatalogue();

        Rational GetGramsPerMeasure(string food, string measure, string? preparation) =>
            catalogue
                .Find(food)!
                .Portions.Single(p => p.Measure == measure && p.Preparation == preparation)
                .ToWeightPortion()
                .GramsPerOne;

        await Assert.That(GetGramsPerMeasure("flour", "cup", null)).IsEqualTo(new Rational(125));
        await Assert
            .That(GetGramsPerMeasure("onion", "cup", "chopped"))
            .IsEqualTo(new Rational(160));
        await Assert
            .That(GetGramsPerMeasure("onion", "cup", "sliced"))
            .IsEqualTo(new Rational(115));
        await Assert.That(GetGramsPerMeasure("garlic", "clove", null)).IsEqualTo(new Rational(3));
        await Assert.That(GetGramsPerMeasure("egg", "large", null)).IsEqualTo(new Rational(50));
        await Assert
            .That(GetGramsPerMeasure("butter", "tbsp", null))
            .IsEqualTo(new Rational(142, 10));
        await Assert.That(catalogue.Find("flour")!.FdcId).IsEqualTo(168894);
    }

    [Test]
    public async Task Eggs_say_an_unsized_count_is_large_and_every_default_is_one_of_the_food_portions()
    {
        var catalogue = FoodSeed.BuildCatalogue();

        await Assert.That(catalogue.Find("egg")!.Unsized).IsEqualTo("large");
        await Assert.That(catalogue.Find("egg-white")!.Unsized).IsEqualTo("large");
        await Assert.That(catalogue.Find("egg-yolk")!.Unsized).IsEqualTo("large");
        await Assert
            .That(
                FoodSeed.Foods.Where(f =>
                    f.Unsized is not null && f.Portions.All(p => p.Measure != f.Unsized)
                )
            )
            .IsEmpty();
    }

    [Test]
    public async Task A_change_to_an_unsized_default_changes_the_hash()
    {
        var foods = FoodSeed.Foods;
        var changed = foods.Select(f => f.Id == "egg" ? f with { Unsized = "medium" } : f).ToList();

        await Assert.That(FoodSeed.Hash(changed)).IsNotEqualTo(FoodSeed.Hash(foods));
    }

    [Test]
    public async Task A_change_to_a_weight_changes_the_hash_so_the_migrator_notices()
    {
        var foods = FoodSeed.Foods;
        var changed = foods
            .Select(f =>
                f.Id == "flour"
                    ? f with
                    {
                        Portions =
                        [
                            .. f.Portions.Select(p => p with { Grams = p.Grams + Rational.One }),
                        ],
                    }
                    : f
            )
            .ToList();

        await Assert.That(FoodSeed.Hash(changed)).IsNotEqualTo(FoodSeed.Hash(foods));
    }

    [Test]
    public async Task The_same_seed_has_the_same_hash_and_a_change_to_a_name_changes_it()
    {
        var foods = FoodSeed.Foods;
        var changed = foods
            .Select(f =>
                f.Id == "butter" ? f with { OtherNames = [.. f.OtherNames, "creamery"] } : f
            )
            .ToList();

        await Assert.That(FoodSeed.Hash(foods)).IsEqualTo(FoodSeed.Hash([.. foods]));
        await Assert.That(FoodSeed.Hash(foods.Reverse())).IsEqualTo(FoodSeed.Hash(foods));
        await Assert.That(FoodSeed.Hash(changed)).IsNotEqualTo(FoodSeed.Hash(foods));
    }

    [Test]
    public async Task The_foods_the_issue_names_are_in_it_with_their_category_and_aisle()
    {
        var butter = FoodSeed.BuildCatalogue().Find("butter")!;

        await Assert.That(butter.Category).IsEqualTo(FoodCategory.Dairy);
        await Assert.That(butter.Aisle).IsEqualTo(FoodAisle.DairyAndEggs);
        await Assert
            .That(FoodSeed.BuildCatalogue().Find("green-onion")!.Aisle)
            .IsEqualTo(FoodAisle.Produce);
        await Assert
            .That(FoodSeed.BuildCatalogue().Find("green-onion")!.OtherNames)
            .Contains("scallion");
    }
}
