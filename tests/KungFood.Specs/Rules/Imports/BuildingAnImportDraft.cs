using KungFood.Domain.Imports;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Imports;

public class BuildingAnImportDraft
{
    private static ExtractedRecipe CreateRecipe(params string[] ingredients) =>
        new()
        {
            Title = "Lentil Stew",
            Ingredients = ingredients,
            StepSections = [new(null, ["Cook."])],
            Method = ExtractionSource.JsonLd,
        };

    private static ImportDraftLine GetOnlyLine(ImportDraft draft) =>
        draft.IngredientGroups.Single().Lines.Single();

    [Test]
    public async Task A_line_the_parser_reads_keeps_its_text_and_gains_an_exact_quantity_unit_food_and_note()
    {
        var draft = ImportDraft.From(CreateRecipe("1½ cups (300 g) brown lentils, rinsed"))!;

        var line = GetOnlyLine(draft);

        await Assert.That(line.Text).IsEqualTo("1½ cups (300 g) brown lentils, rinsed");
        await Assert.That(line.Unsure).IsFalse();
        await Assert.That(line.Quantity!.Kind).IsEqualTo(QuantityKind.Exact);
        await Assert.That(line.Quantity.Lo).IsEqualTo(new Rational(3, 2));
        await Assert.That(line.Quantity.Unit).IsEqualTo(Unit.Cup);
        await Assert.That(line.Food).IsEqualTo("brown lentils");
        await Assert.That(line.Note).IsEqualTo("300 g, rinsed");
    }

    [Test]
    public async Task A_range_stays_an_exact_range_and_a_third_stays_a_third()
    {
        var draft = ImportDraft.From(CreateRecipe("2-3 tbsp olive oil", "1/3 cup sugar"))!;

        var lines = draft.IngredientGroups.Single().Lines;

        await Assert.That(lines[0].Quantity!.Kind).IsEqualTo(QuantityKind.Range);
        await Assert.That(lines[0].Quantity!.Lo).IsEqualTo(new Rational(2));
        await Assert.That(lines[0].Quantity!.Hi).IsEqualTo(new Rational(3));
        await Assert.That(lines[1].Quantity!.Lo).IsEqualTo(new Rational(1, 3));
    }

    [Test]
    public async Task A_line_with_a_food_and_no_amount_is_read_without_a_quantity_and_is_not_unsure()
    {
        var draft = ImportDraft.From(CreateRecipe("Salt, to taste"))!;

        var line = GetOnlyLine(draft);

        await Assert.That(line.Unsure).IsFalse();
        await Assert.That(line.Quantity).IsNull();
        await Assert.That(line.Food).IsEqualTo("Salt");
    }

    [Test]
    [Arguments("???")]
    [Arguments("2 -")]
    [Arguments("1/0 cup flour")]
    public async Task A_line_the_parser_cannot_read_is_flagged_and_kept_exactly_as_written(
        string text
    )
    {
        var draft = ImportDraft.From(CreateRecipe(text))!;

        var line = GetOnlyLine(draft);

        await Assert.That(line.Text).IsEqualTo(text);
        await Assert.That(line.Unsure).IsTrue();
        await Assert.That(line.Quantity).IsNull();
        await Assert.That(line.Food).IsNull();
        await Assert.That(line.Note).IsNull();
    }

    [Test]
    public async Task An_amount_too_large_for_the_recipe_api_is_flagged_and_kept_as_written()
    {
        var text = "99999999999999999999999 cups flour";

        var line = GetOnlyLine(ImportDraft.From(CreateRecipe(text))!);

        await Assert.That(line.Text).IsEqualTo(text);
        await Assert.That(line.Unsure).IsTrue();
        await Assert.That(line.Quantity).IsNull();
    }

    [Test]
    public async Task Lines_come_out_in_the_pages_order_with_none_merged_dropped_or_reworded()
    {
        var lines = new[] { "2 eggs", "2 eggs", "  a pinch of  salt ", "1 cup milk" };

        var draft = ImportDraft.From(CreateRecipe(lines))!;

        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(l => l.Text))
            .IsEquivalentTo(lines, CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_ingredients_are_one_unnamed_group()
    {
        var draft = ImportDraft.From(CreateRecipe("2 eggs", "1 cup milk"))!;

        await Assert.That(draft.IngredientGroups.Count).IsEqualTo(1);
        await Assert.That(draft.IngredientGroups[0].Name).IsNull();
    }

    [Test]
    public async Task Recovered_groups_become_ingredient_groups_with_their_names_and_each_line_read()
    {
        var recipe = CreateRecipe("1 cup milk", "2 eggs", "salt") with
        {
            IngredientGroups = [new("Batter", ["1 cup milk", "2 eggs"]), new(null, ["salt"])],
        };

        var draft = ImportDraft.From(recipe)!;

        await Assert
            .That(draft.IngredientGroups.Select(g => g.Name))
            .IsEquivalentTo(["Batter", null], CollectionOrdering.Matching);
        await Assert
            .That(draft.IngredientGroups.Select(g => g.Lines.Count))
            .IsEquivalentTo([2, 1], CollectionOrdering.Matching);
        await Assert.That(draft.IngredientGroups[0].Lines[0].Food).IsEqualTo("milk");
        await Assert.That(draft.IngredientGroups[0].Lines[0].Quantity!.Unit).IsEqualTo(Unit.Cup);
        await Assert.That(draft.IngredientGroups[1].Lines[0].Text).IsEqualTo("salt");
    }

    [Test]
    public async Task Step_sections_become_step_groups_with_their_names_and_order()
    {
        var recipe = CreateRecipe("2 eggs") with
        {
            StepSections =
            [
                new(null, ["Preheat."]),
                new("Batter", ["Whisk.", "Rest."]),
                new("To serve", ["Plate."]),
            ],
        };

        var draft = ImportDraft.From(recipe)!;

        await Assert
            .That(draft.StepGroups.Select(g => g.Name))
            .IsEquivalentTo([null, "Batter", "To serve"], CollectionOrdering.Matching);
        await Assert
            .That(draft.StepGroups.SelectMany(g => g.Steps))
            .IsEquivalentTo(["Preheat.", "Whisk.", "Rest.", "Plate."], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Notes_yield_times_image_author_source_and_method_are_carried_over()
    {
        var recipe = CreateRecipe("2 eggs") with
        {
            Notes = ["Keeps three days.", "Freezes well."],
            Yield = "6 servings",
            PrepTime = TimeSpan.FromMinutes(15),
            CookTime = TimeSpan.FromMinutes(40),
            TotalTime = TimeSpan.FromMinutes(55),
            ImageUrl = "https://example.com/stew.jpg",
            Author = "Marta Holloway",
            SourceUrl = "https://example.com/stew",
            Method = ExtractionSource.Microdata,
        };

        var draft = ImportDraft.From(recipe)!;

        await Assert
            .That(draft.Notes)
            .IsEquivalentTo(["Keeps three days.", "Freezes well."], CollectionOrdering.Matching);
        await Assert.That(draft.Yield).IsEqualTo("6 servings");
        await Assert.That(draft.PrepTime).IsEqualTo(TimeSpan.FromMinutes(15));
        await Assert.That(draft.CookTime).IsEqualTo(TimeSpan.FromMinutes(40));
        await Assert.That(draft.TotalTime).IsEqualTo(TimeSpan.FromMinutes(55));
        await Assert.That(draft.ImageUrl).IsEqualTo("https://example.com/stew.jpg");
        await Assert.That(draft.Author).IsEqualTo("Marta Holloway");
        await Assert.That(draft.SourceUrl).IsEqualTo("https://example.com/stew");
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.Microdata);
        await Assert.That(draft.Completeness).IsEqualTo(CompletenessScore.Assess(recipe));
    }

    [Test]
    public async Task A_title_alone_still_makes_a_draft_and_nothing_at_all_makes_none()
    {
        var titleOnly = new ExtractedRecipe { Title = "Toast", Method = ExtractionSource.JsonLd };
        var nothing = new ExtractedRecipe { Method = ExtractionSource.JsonLd };

        await Assert.That(ImportDraft.From(titleOnly)).IsNotNull();
        await Assert.That(ImportDraft.From(titleOnly)!.IngredientGroups).IsEmpty();
        await Assert.That(ImportDraft.From(nothing)).IsNull();
    }

    [Test]
    public async Task The_same_extracted_recipe_always_gives_the_same_draft()
    {
        var recipe = CreateRecipe("1½ cups flour", "???", "2-3 eggs");

        var first = ImportDraft.From(recipe)!;
        var second = ImportDraft.From(recipe)!;

        await Assert
            .That(first.IngredientGroups.Single().Lines)
            .IsEquivalentTo(second.IngredientGroups.Single().Lines, CollectionOrdering.Matching);
    }
}
