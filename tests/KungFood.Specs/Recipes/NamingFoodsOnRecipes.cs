using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using KungFood.Testing;

namespace KungFood.Specs.Recipes;

public class NamingFoodsOnRecipes
{
    private static async Task<Recipe> Wrote(
        SpecSystem system,
        SignedUpAccount who,
        string title,
        params string[] lines
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    who.Caller,
                    title,
                    [
                        new IngredientGroupDraft(
                            null,
                            [
                                .. lines.Select(l => new IngredientLineDraft(
                                    l,
                                    null,
                                    null,
                                    null,
                                    null,
                                    null
                                )),
                            ]
                        ),
                    ],
                    [new StepGroupDraft(null, [new StepDraft("Mix.")])]
                )
            )
        ).Value;

    private static async Task<Recipe> Read(SpecSystem system, SignedUpAccount who, Guid id) =>
        (await system.Send<Result<Recipe>>(new GetRecipe(who.Caller, id))).Value;

    private static async Task<IReadOnlyList<RecipeListing>> Found(
        SpecSystem system,
        SignedUpAccount who,
        string search
    ) =>
        (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(who.Caller, search)
            )
        ).Value;

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    [Test]
    public async Task A_line_read_names_its_food_with_category_and_aisle()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(system, sam, "Shortbread", "1 cup unsalted butter, softened");

        var read = await Read(system, sam, made.Id);

        var line = read.IngredientGroups.Single().Lines.Single();
        await Assert.That(line.KnownFood?.Id).IsEqualTo("butter");
        await Assert.That(line.KnownFood?.Name).IsEqualTo("Butter");
        await Assert.That(line.KnownFood?.Category).IsEqualTo(FoodCategory.Dairy);
        await Assert.That(line.KnownFood?.Aisle).IsEqualTo(FoodAisle.DairyAndEggs);
    }

    [Test]
    public async Task A_line_with_a_food_the_catalogue_does_not_know_names_no_food()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(system, sam, "Potion", "2 tbsp dragon scales", "1 pinch pepper");

        var read = await Read(system, sam, made.Id);

        await Assert
            .That(read.IngredientGroups.Single().Lines.Count(l => l.KnownFood is null))
            .IsEqualTo(2);
    }

    [Test]
    public async Task The_food_is_worked_out_on_every_read_and_never_stored_on_the_recipe()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(system, sam, "Salad", "2 green onions, sliced");

        var stored = await system
            .Fake<InMemoryRecipeRepository>()
            .FindAsync(sam.Caller.HouseholdId, made.Id);
        var read = await Read(system, sam, made.Id);

        await Assert.That(stored!.IngredientGroups.Single().Lines.Single().KnownFood).IsNull();
        await Assert
            .That(read.IngredientGroups.Single().Lines.Single().KnownFood?.Id)
            .IsEqualTo("green-onion");
    }

    [Test]
    public async Task A_search_for_another_name_of_a_food_finds_the_recipe_and_says_which_line()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var salad = await Wrote(
            system,
            sam,
            "Potato Salad",
            "1 kg potatoes",
            "2 green onions, sliced"
        );
        await Wrote(system, sam, "Plain Rice", "1 cup rice");

        var found = await Found(system, sam, "scallions");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([salad.Id]);
        await Assert
            .That(found[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Ingredient, "2 green onions, sliced"));
    }

    [Test]
    public async Task A_search_for_a_word_of_the_line_itself_still_finds_it_as_before()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var salad = await Wrote(system, sam, "Salad", "2 green onions, sliced");

        var found = await Found(system, sam, "green onions");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([salad.Id]);
    }

    [Test]
    public async Task A_search_for_a_food_nothing_has_finds_nothing_and_an_unknown_food_changes_nothing()
    {
        var (system, sam) = await StartAsync();
        await Wrote(system, sam, "Potion", "2 tbsp dragon scales");
        await using var _ = system;

        await Assert.That(await Found(system, sam, "scallions")).IsEmpty();
        await Assert.That((await Found(system, sam, "dragon")).Count).IsEqualTo(1);
    }
}
