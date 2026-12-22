using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Recipes.RecipeHistoryScenes;

namespace KungFood.Integration.Tests.Recipes;

public class ComparingRecipeVersions
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_changed_amount_reads_as_the_old_and_the_new_exact_quantity_and_unit()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var batter = first.IngredientGroups[0];

        await Save(
            App,
            sam,
            first,
            "Pancakes",
            [
                new IngredientGroupInput(
                    "Batter",
                    [WithAmount(batter.Lines[0], 5, 2), ToDraft(batter.Lines[1])],
                    batter.Id
                ),
                ToDraft(first.IngredientGroups[1]),
            ]
        );

        var changes = await Compare(sam, first);
        var change = changes.OfType<IngredientAmountChanged>().Single();
        await Assert
            .That(change.Before.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(2), Unit.Cup));
        await Assert
            .That(change.After.Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(5, 2), Unit.Cup));
        await Assert.That(change.After.Id).IsEqualTo(batter.Lines[0].Id);
    }

    [Test]
    public async Task A_changed_unit_with_the_same_number_is_an_amount_change()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var batter = first.IngredientGroups[0];

        await Save(
            App,
            sam,
            first,
            "Pancakes",
            [
                new IngredientGroupInput(
                    "Batter",
                    [ToDraft(batter.Lines[0]) with { Unit = "tbsp" }, ToDraft(batter.Lines[1])],
                    batter.Id
                ),
                ToDraft(first.IngredientGroups[1]),
            ]
        );

        var changes = await Compare(sam, first);
        await Assert.That(changes.Single()).IsTypeOf<IngredientAmountChanged>();
    }

    [Test]
    public async Task An_added_line_a_removed_line_and_a_moved_line_are_told_apart()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var batter = first.IngredientGroups[0];
        var topping = first.IngredientGroups[1];
        var flour = batter.Lines[0];
        var eggs = batter.Lines[1];
        var syrup = topping.Lines[0];

        await Save(
            App,
            sam,
            first,
            "Pancakes",
            [
                new IngredientGroupInput(
                    "Batter",
                    [
                        ToDraft(flour),
                        new IngredientLineInput("1 tsp salt", 1, 1, "tsp", "salt", null),
                    ],
                    batter.Id
                ),
                new IngredientGroupInput("Topping", [ToDraft(eggs)], topping.Id),
            ]
        );

        var changes = await Compare(sam, first);
        var added = changes.OfType<IngredientLineAdded>().Single();
        var removed = changes.OfType<IngredientLineRemoved>().Single();
        var moved = changes.OfType<IngredientLineMoved>().Single();
        await Assert.That(added.Line.Text).IsEqualTo("1 tsp salt");
        await Assert.That(added.GroupName).IsEqualTo("Batter");
        await Assert.That(removed.Line.Id).IsEqualTo(syrup.Id);
        await Assert.That(removed.GroupName).IsEqualTo("Topping");
        await Assert.That(moved.Line.Id).IsEqualTo(eggs.Id);
        await Assert.That(moved.FromGroupName).IsEqualTo("Batter");
        await Assert.That(moved.ToGroupName).IsEqualTo("Topping");
        await Assert.That(changes).Count().IsEqualTo(3);
    }

    [Test]
    public async Task A_renamed_group_is_a_rename_and_not_a_removal_and_an_addition()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var batter = first.IngredientGroups[0];

        await Save(
            App,
            sam,
            first,
            "Pancakes",
            [
                new IngredientGroupInput(
                    "Wet and dry",
                    [.. batter.Lines.Select(ToDraft)],
                    batter.Id
                ),
                ToDraft(first.IngredientGroups[1]),
            ]
        );

        var changes = await Compare(sam, first);
        var renamed = (IngredientGroupRenamed)changes.Single();
        await Assert.That(renamed.From).IsEqualTo("Batter");
        await Assert.That(renamed.To).IsEqualTo("Wet and dry");
    }

    [Test]
    public async Task A_title_a_step_and_a_group_added_and_removed_are_reported()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var steps = first.StepGroups[0];

        await Save(
            App,
            sam,
            first,
            "Fluffy pancakes",
            [ToDraft(first.IngredientGroups[0]), new IngredientGroupInput("Garnish", [])],
            [
                new StepGroupInput(
                    null,
                    [new StepInput("Whisk well.", steps.Steps[0].Id), new StepInput("Serve.")],
                    steps.Id
                ),
            ]
        );

        var changes = await Compare(sam, first);
        await Assert.That(changes.OfType<TitleChanged>().Single().To).IsEqualTo("Fluffy pancakes");
        await Assert
            .That(changes.OfType<IngredientGroupAdded>().Single().Name)
            .IsEqualTo("Garnish");
        await Assert
            .That(changes.OfType<IngredientGroupRemoved>().Single().Name)
            .IsEqualTo("Topping");
        await Assert
            .That(changes.OfType<StepTextChanged>().Single().After.Text)
            .IsEqualTo("Whisk well.");
        await Assert.That(changes.OfType<StepAdded>().Single().Step.Text).IsEqualTo("Serve.");
        await Assert.That(changes.OfType<StepRemoved>().Single().Step.Text).IsEqualTo("Fry.");
    }

    [Test]
    public async Task Food_note_and_text_changes_are_reported_on_their_own()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var batter = first.IngredientGroups[0];

        await Save(
            App,
            sam,
            first,
            "Pancakes",
            [
                new IngredientGroupInput(
                    "Batter",
                    [
                        ToDraft(batter.Lines[0]) with
                        {
                            Food = "plain flour",
                        },
                        ToDraft(batter.Lines[1]) with
                        {
                            Note = "beaten",
                            Text = "2 eggs, beaten",
                        },
                    ],
                    batter.Id
                ),
                ToDraft(first.IngredientGroups[1]),
            ]
        );

        var changes = await Compare(sam, first);
        await Assert
            .That(changes.OfType<IngredientFoodChanged>().Single().After.Food)
            .IsEqualTo("plain flour");
        await Assert
            .That(changes.OfType<IngredientNoteChanged>().Single().After.Note)
            .IsEqualTo("beaten");
        await Assert
            .That(changes.OfType<IngredientTextChanged>().Single().After.Text)
            .IsEqualTo("2 eggs, beaten");
        await Assert.That(changes).Count().IsEqualTo(3);
    }

    [Test]
    public async Task Reordered_groups_and_lines_are_reported_as_reordered_not_as_additions()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var batter = first.IngredientGroups[0];

        await Save(
            App,
            sam,
            first,
            "Pancakes",
            [
                ToDraft(first.IngredientGroups[1]),
                new IngredientGroupInput(
                    "Batter",
                    [ToDraft(batter.Lines[1]), ToDraft(batter.Lines[0])],
                    batter.Id
                ),
            ]
        );

        var changes = await Compare(sam, first);
        var reordered = changes.OfType<RecipePartsReordered>().ToList();
        await Assert
            .That(reordered.Select(r => r.Part))
            .IsEquivalentTo([RecipePart.IngredientGroups, RecipePart.IngredientLines]);
        await Assert.That(reordered[1].GroupName).IsEqualTo("Batter");
        await Assert.That(changes).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Two_identical_versions_have_no_changes()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        await Save(App, sam, first, first.Title);

        await Assert.That(await Compare(sam, first)).IsEmpty();
    }

    private async Task<IReadOnlyList<RecipeChange>> Compare(Caller account, Recipe recipe) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(account, recipe.Id, 1, 2)
            )
        ).Value;
}
