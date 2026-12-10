using System.Text.RegularExpressions;
using KungFood.Domain.Foods;

namespace KungFood.Specs.Foods;

public partial class TheFoodSeed
{
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Slug();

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

        await Assert.That(foods.Where(f => !Slug().IsMatch(f.Id))).IsEmpty();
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
    public async Task No_two_foods_share_a_name_so_a_name_is_never_ambiguous()
    {
        await Assert.That(() => FoodSeed.Catalogue()).ThrowsNothing();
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
        var butter = FoodSeed.Catalogue().Find("butter")!;

        await Assert.That(butter.Category).IsEqualTo(FoodCategory.Dairy);
        await Assert.That(butter.Aisle).IsEqualTo(FoodAisle.DairyAndEggs);
        await Assert
            .That(FoodSeed.Catalogue().Find("green-onion")!.Aisle)
            .IsEqualTo(FoodAisle.Produce);
        await Assert
            .That(FoodSeed.Catalogue().Find("green-onion")!.OtherNames)
            .Contains("scallion");
    }
}
