using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using KungFood.Testing;

namespace KungFood.Specs.Recipes;

public class WeighingFoodsOnRecipes
{
    private static IngredientLineDraft Line(
        string text,
        long? amount,
        string? unit,
        string food,
        long? amountTo = null
    ) =>
        new(
            text,
            amount,
            amount is null ? null : 1,
            unit,
            food,
            null,
            amountTo,
            amountTo is null ? null : 1
        );

    private static async Task<Recipe> Wrote(
        SpecSystem system,
        SignedUpAccount who,
        params IngredientLineDraft[] lines
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    who.Caller,
                    "Weighed",
                    [new IngredientGroupDraft(null, [.. lines])],
                    [new StepGroupDraft(null, [new StepDraft("Mix.")])]
                )
            )
        ).Value;

    private static async Task<IReadOnlyList<IngredientLine>> ReadLines(
        SpecSystem system,
        SignedUpAccount who,
        Guid id
    ) =>
        (await system.Send<Result<Recipe>>(new GetRecipe(who.Caller, id)))
            .Value.IngredientGroups.SelectMany(g => g.Lines)
            .ToList();

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static async Task Weighs(IngredientLine line, Rational grams)
    {
        await Assert.That(line.EstimatedWeight).IsNotNull().Because(line.Text);
        await Assert.That(line.EstimatedWeight!.Grams).IsEqualTo(grams).Because(line.Text);
        await Assert.That(line.EstimatedWeight.GramsTo).IsNull().Because(line.Text);
        await Assert.That(line.EstimatedWeight.Estimated).IsTrue().Because(line.Text);
    }

    [Test]
    public async Task Two_cups_of_all_purpose_flour_weigh_250_grams_from_USDAs_125_a_cup()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(
            system,
            sam,
            Line("2 cups all-purpose flour", 2, "cup", "all-purpose flour")
        );

        var lines = await ReadLines(system, sam, made.Id);

        await Weighs(lines.Single(), 250);
    }

    [Test]
    public async Task A_cup_of_chopped_onion_and_a_cup_of_sliced_onion_weigh_differently()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(
            system,
            sam,
            Line("1 cup chopped onion", 1, "cup", "onion"),
            Line("1 cup sliced onion", 1, "cup", "onion")
        );

        var lines = await ReadLines(system, sam, made.Id);

        await Weighs(lines[0], 160);
        await Weighs(lines[1], 115);
    }

    [Test]
    public async Task Three_cloves_of_garlic_weigh_9_grams_and_two_large_eggs_100()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(
            system,
            sam,
            Line("3 cloves garlic", 3, null, "cloves garlic"),
            Line("2 large eggs", 2, null, "large eggs")
        );

        var lines = await ReadLines(system, sam, made.Id);

        await Weighs(lines[0], 9);
        await Weighs(lines[1], 100);
    }

    [Test]
    public async Task Eggs_with_no_size_are_large_ones_and_a_named_size_is_taken_as_written()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(
            system,
            sam,
            Line("3 eggs", 3, null, "eggs"),
            Line("3 medium eggs", 3, null, "medium eggs")
        );

        var lines = await ReadLines(system, sam, made.Id);

        await Weighs(lines[0], 150);
        await Weighs(lines[1], 132);
    }

    [Test]
    public async Task A_tablespoon_of_butter_weighs_its_own_tablespoon_weight_exactly()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(system, sam, Line("1 tbsp butter", 1, "tbsp", "butter"));

        var lines = await ReadLines(system, sam, made.Id);

        await Weighs(lines.Single(), new Rational(71, 5));
    }

    [Test]
    public async Task A_range_of_amounts_weighs_as_a_range()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(
            system,
            sam,
            Line("2 to 3 cloves garlic", 2, null, "cloves garlic", 3)
        );

        var line = (await ReadLines(system, sam, made.Id)).Single();

        await Assert.That(line.EstimatedWeight?.Grams).IsEqualTo(new Rational(6));
        await Assert.That(line.EstimatedWeight?.GramsTo).IsEqualTo(new Rational(9));
    }

    [Test]
    public async Task A_line_gets_no_weight_when_nothing_fits_the_amount()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(
            system,
            sam,
            Line("2 tbsp dragon scales", 2, "tbsp", "dragon scales"),
            Line("1 cup tofu", 1, "cup", "tofu"),
            Line("2 cloves ginger", 2, null, "cloves ginger"),
            Line("salt, to taste", null, null, "salt"),
            Line("a handful of flour", null, null, "flour"),
            Line("1 extra large onion", 1, null, "extra large onion"),
            Line("1 cup diced onion", 1, "cup", "diced onion")
        );

        var lines = await ReadLines(system, sam, made.Id);

        await Assert.That(lines.Where(l => l.EstimatedWeight is not null)).IsEmpty();
    }

    [Test]
    public async Task A_weight_the_line_states_is_not_an_estimate_and_is_left_to_the_line()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(
            system,
            sam,
            Line("200 g flour", 200, "g", "flour"),
            Line("1 lb butter", 1, "lb", "butter")
        );

        var lines = await ReadLines(system, sam, made.Id);

        await Assert.That(lines.Select(l => l.KnownFood!.Id)).IsEquivalentTo(["flour", "butter"]);
        await Assert.That(lines.Where(l => l.EstimatedWeight is not null)).IsEmpty();
    }

    [Test]
    public async Task The_weight_is_worked_out_on_every_read_and_never_stored_on_the_recipe()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(
            system,
            sam,
            Line("2 cups all-purpose flour", 2, "cup", "all-purpose flour")
        );

        var stored = await system
            .Fake<InMemoryRecipeRepository>()
            .FindAsync(sam.Caller.HouseholdId, made.Id);
        var read = await ReadLines(system, sam, made.Id);

        await Assert
            .That(stored!.IngredientGroups.Single().Lines.Single().EstimatedWeight)
            .IsNull();
        await Assert.That(read.Single().EstimatedWeight).IsNotNull();
    }
}
