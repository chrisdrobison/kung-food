using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Recipes.RecipeHistoryFixtures;

namespace KungFood.Specs.Recipes;

public class ComparingRecipeVersions
{
    [Test]
    public async Task A_changed_amount_reads_as_the_old_and_the_new_exact_quantity_and_unit()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var batter = first.IngredientGroups[0];

        await Save(
            system,
            sam.Caller,
            first,
            "Pancakes",
            [
                new IngredientGroupDraft(
                    "Batter",
                    [WithAmount(batter.Lines[0], 5, 2), Keep(batter.Lines[1])],
                    batter.Id
                ),
                Keep(first.IngredientGroups[1]),
            ]
        );

        var changes = await Compare(system, sam, first);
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var batter = first.IngredientGroups[0];

        await Save(
            system,
            sam.Caller,
            first,
            "Pancakes",
            [
                new IngredientGroupDraft(
                    "Batter",
                    [Keep(batter.Lines[0]) with { Unit = "tbsp" }, Keep(batter.Lines[1])],
                    batter.Id
                ),
                Keep(first.IngredientGroups[1]),
            ]
        );

        var changes = await Compare(system, sam, first);
        await Assert.That(changes.Single()).IsTypeOf<IngredientAmountChanged>();
    }

    [Test]
    public async Task An_added_line_a_removed_line_and_a_moved_line_are_told_apart()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var batter = first.IngredientGroups[0];
        var topping = first.IngredientGroups[1];
        var flour = batter.Lines[0];
        var eggs = batter.Lines[1];
        var syrup = topping.Lines[0];

        await Save(
            system,
            sam.Caller,
            first,
            "Pancakes",
            [
                new IngredientGroupDraft(
                    "Batter",
                    [Keep(flour), new IngredientLineDraft("1 tsp salt", 1, 1, "tsp", "salt", null)],
                    batter.Id
                ),
                new IngredientGroupDraft("Topping", [Keep(eggs)], topping.Id),
            ]
        );

        var changes = await Compare(system, sam, first);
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var batter = first.IngredientGroups[0];

        await Save(
            system,
            sam.Caller,
            first,
            "Pancakes",
            [
                new IngredientGroupDraft("Wet and dry", [.. batter.Lines.Select(Keep)], batter.Id),
                Keep(first.IngredientGroups[1]),
            ]
        );

        var changes = await Compare(system, sam, first);
        var renamed = (IngredientGroupRenamed)changes.Single();
        await Assert.That(renamed.From).IsEqualTo("Batter");
        await Assert.That(renamed.To).IsEqualTo("Wet and dry");
    }

    [Test]
    public async Task A_title_a_step_and_a_group_added_and_removed_are_reported()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var steps = first.StepGroups[0];

        await Save(
            system,
            sam.Caller,
            first,
            "Fluffy pancakes",
            [Keep(first.IngredientGroups[0]), new IngredientGroupDraft("Garnish", [])],
            [
                new StepGroupDraft(
                    null,
                    [new StepDraft("Whisk well.", steps.Steps[0].Id), new StepDraft("Serve.")],
                    steps.Id
                ),
            ]
        );

        var changes = await Compare(system, sam, first);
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var batter = first.IngredientGroups[0];

        await Save(
            system,
            sam.Caller,
            first,
            "Pancakes",
            [
                new IngredientGroupDraft(
                    "Batter",
                    [
                        Keep(batter.Lines[0]) with
                        {
                            Food = "plain flour",
                        },
                        Keep(batter.Lines[1]) with
                        {
                            Note = "beaten",
                            Text = "2 eggs, beaten",
                        },
                    ],
                    batter.Id
                ),
                Keep(first.IngredientGroups[1]),
            ]
        );

        var changes = await Compare(system, sam, first);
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var batter = first.IngredientGroups[0];

        await Save(
            system,
            sam.Caller,
            first,
            "Pancakes",
            [
                Keep(first.IngredientGroups[1]),
                new IngredientGroupDraft(
                    "Batter",
                    [Keep(batter.Lines[1]), Keep(batter.Lines[0])],
                    batter.Id
                ),
            ]
        );

        var changes = await Compare(system, sam, first);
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        await Save(system, sam.Caller, first, first.Title);

        await Assert.That(await Compare(system, sam, first)).IsEmpty();
    }

    private static async Task<IReadOnlyList<RecipeChange>> Compare(
        SpecSystem system,
        SignedUpAccount account,
        Recipe recipe
    ) =>
        (
            await system.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(account.Caller, recipe.Id, 1, 2)
            )
        ).Value;
}
