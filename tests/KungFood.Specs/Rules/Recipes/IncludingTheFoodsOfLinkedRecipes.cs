using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Recipes;

public class IncludingTheFoodsOfLinkedRecipes
{
    private static readonly Food Peanut = CreateFood("peanut");
    private static readonly Food Lime = CreateFood("lime");
    private static readonly Food Rice = CreateFood("rice");

    private static readonly Guid Bowl = Guid.NewGuid();
    private static readonly Guid Satay = Guid.NewGuid();
    private static readonly Guid Sauce = Guid.NewGuid();

    private static Food CreateFood(string id) =>
        new(id, id, [], FoodCategory.Vegetable, FoodAisle.Produce);

    private static RecipeLineText CreateLine(Guid recipe, Guid? linked = null) =>
        new(recipe, Guid.NewGuid(), "a line", null, linked);

    private static Dictionary<Guid, IReadOnlyList<LineFood>> MatchFoods(
        params (RecipeLineText Line, Food Food)[] matched
    ) =>
        matched
            .GroupBy(m => m.Line.RecipeId)
            .ToDictionary(
                g => g.Key,
                g =>
                    (IReadOnlyList<LineFood>)[.. g.Select(m => new LineFood(m.Line.LineId, m.Food))]
            );

    private static (Guid, string)[] ListFoods(IReadOnlyList<LineFood> foods) =>
        [.. foods.Select(f => (f.LineId, f.Food.Id))];

    [Test]
    public async Task A_linked_recipes_foods_count_on_the_linking_line_after_its_own_in_line_order()
    {
        var first = CreateLine(Satay);
        var link = CreateLine(Satay, Sauce);
        var last = CreateLine(Satay);
        var peanuts = CreateLine(Sauce);
        var limes = CreateLine(Sauce);

        var foods = LinkedFoods.IncludeLinkedFoods(
            MatchFoods((first, Rice), (link, Rice), (last, Lime), (peanuts, Peanut), (limes, Rice)),
            [first, link, last, peanuts, limes]
        );

        await Assert
            .That(ListFoods(foods[Satay]))
            .IsEquivalentTo(
                [
                    (first.LineId, "rice"),
                    (link.LineId, "rice"),
                    (link.LineId, "peanut"),
                    (last.LineId, "lime"),
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Two_lines_of_one_food_in_the_linked_recipe_name_the_linking_line_once()
    {
        var link = CreateLine(Satay, Sauce);
        var peanuts = CreateLine(Sauce);
        var more = CreateLine(Sauce);

        var foods = LinkedFoods.IncludeLinkedFoods(
            MatchFoods((peanuts, Peanut), (more, Peanut)),
            [link, peanuts, more]
        );

        await Assert.That(ListFoods(foods[Satay])).IsEquivalentTo([(link.LineId, "peanut")]);
    }

    [Test]
    public async Task Links_are_followed_at_any_depth()
    {
        var bowl = CreateLine(Bowl, Satay);
        var satay = CreateLine(Satay, Sauce);
        var peanuts = CreateLine(Sauce);

        var foods = LinkedFoods.IncludeLinkedFoods(
            MatchFoods((peanuts, Peanut)),
            [bowl, satay, peanuts]
        );

        await Assert.That(ListFoods(foods[Bowl])).IsEquivalentTo([(bowl.LineId, "peanut")]);
    }

    [Test]
    public async Task Two_recipes_that_link_to_each_other_have_each_others_foods()
    {
        var satay = CreateLine(Satay, Sauce);
        var rice = CreateLine(Satay);
        var sauce = CreateLine(Sauce, Satay);
        var peanuts = CreateLine(Sauce);

        var foods = LinkedFoods.IncludeLinkedFoods(
            MatchFoods((rice, Rice), (peanuts, Peanut)),
            [satay, rice, sauce, peanuts]
        );

        await Assert
            .That(ListFoods(foods[Satay]))
            .IsEquivalentTo([(satay.LineId, "peanut"), (rice.LineId, "rice")]);
        await Assert
            .That(ListFoods(foods[Sauce]))
            .IsEquivalentTo([(sauce.LineId, "rice"), (peanuts.LineId, "peanut")]);
    }
}
