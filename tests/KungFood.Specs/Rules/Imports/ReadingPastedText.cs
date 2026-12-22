using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class ReadingPastedText
{
    private const string Stew = """
        Smoky Lentil Stew

        Ingredients
        1½ cups brown lentils, rinsed
        2 tbsp olive oil
        1 onion, diced

        Method
        1. Heat the oil in a pot.
        2. Add the onion and the lentils, cover with water and simmer for 25 minutes.
        """;

    private static IEnumerable<string> GetIngredientLines(ExtractedRecipe recipe) =>
        recipe.Ingredients;

    [Test]
    public async Task Text_with_a_title_an_ingredients_heading_and_a_method_heading_gives_that_title_those_lines_and_those_steps()
    {
        var recipe = PastedTextReader.Read(Stew);

        await Assert.That(recipe.Title).IsEqualTo("Smoky Lentil Stew");
        await Assert
            .That(GetIngredientLines(recipe))
            .IsEquivalentTo([
                "1½ cups brown lentils, rinsed",
                "2 tbsp olive oil",
                "1 onion, diced",
            ]);
        await Assert
            .That(recipe.Steps)
            .IsEquivalentTo([
                "Heat the oil in a pot.",
                "Add the onion and the lentils, cover with water and simmer for 25 minutes.",
            ]);
        await Assert.That(recipe.Method).IsEqualTo(ExtractionSource.PastedText);
        await Assert.That(recipe.Unsplit).IsFalse();
    }

    [Test]
    public async Task Windows_line_endings_read_the_same_as_unix_ones()
    {
        var windows = PastedTextReader.Read(Stew.Replace("\n", "\r\n"));
        var classic = PastedTextReader.Read(Stew.Replace("\n", "\r"));

        var unix = PastedTextReader.Read(Stew);
        foreach (var recipe in new[] { windows, classic })
        {
            await Assert.That(recipe.Title).IsEqualTo(unix.Title);
            await Assert.That(recipe.Ingredients).IsEquivalentTo(unix.Ingredients);
            await Assert.That(recipe.Steps).IsEquivalentTo(unix.Steps);
        }
    }

    [Test]
    public async Task Markdown_headings_bold_headings_colons_and_the_other_heading_words_are_found_whatever_their_case()
    {
        var recipe = PastedTextReader.Read(
            """
            # Flatbread

            ## What you need:
            - 2 cups flour
            * 1 cup yogurt
            • 1 tsp salt

            **DIRECTIONS**
            Mix everything.
            Roll it out.
            """
        );

        await Assert.That(recipe.Title).IsEqualTo("Flatbread");
        await Assert
            .That(recipe.Ingredients)
            .IsEquivalentTo(["2 cups flour", "1 cup yogurt", "1 tsp salt"]);
        await Assert.That(recipe.Steps).IsEquivalentTo(["Mix everything.", "Roll it out."]);
    }

    [Test]
    [Arguments("Ingredients")]
    [Arguments("INGREDIENT LIST")]
    [Arguments("What you need")]
    [Arguments("You will need:")]
    [Arguments("### Ingredients")]
    [Arguments("**Ingredients:**")]
    public async Task Every_ingredients_heading_form_starts_the_ingredient_lines(string heading)
    {
        var recipe = PastedTextReader.Read($"Flatbread\n{heading}\n2 cups flour\nMethod\nMix.");

        await Assert.That(recipe.Ingredients).IsEquivalentTo(["2 cups flour"]);
        await Assert.That(recipe.Steps).IsEquivalentTo(["Mix."]);
    }

    [Test]
    [Arguments("Method")]
    [Arguments("Instructions")]
    [Arguments("directions:")]
    [Arguments("Steps")]
    [Arguments("Preparation")]
    [Arguments("How to make it")]
    public async Task Every_method_heading_form_starts_the_steps(string heading)
    {
        var recipe = PastedTextReader.Read(
            $"Flatbread\nIngredients\n2 cups flour\n{heading}\nMix."
        );

        await Assert.That(recipe.Steps).IsEquivalentTo(["Mix."]);
    }

    [Test]
    public async Task A_heading_inside_a_line_is_not_a_heading()
    {
        var recipe = PastedTextReader.Read(
            "Flatbread\nIngredients\n2 cups flour\nMethod\nFollow the method on the box."
        );

        await Assert.That(recipe.Steps).IsEquivalentTo(["Follow the method on the box."]);
    }

    [Test]
    public async Task A_sub_heading_inside_the_ingredients_starts_a_named_group()
    {
        var recipe = PastedTextReader.Read(
            """
            Lentil Stew
            Ingredients
            1 cup lentils
            For the sauce
            2 tbsp tahini
            Topping:
            1 handful parsley
            ### Optional
            1 lemon
            Method
            Cook.
            """
        );

        await Assert
            .That(recipe.IngredientGroups.Select(group => group.Name))
            .IsEquivalentTo([null, "For the sauce", "Topping", "Optional"]);
        await Assert
            .That(recipe.IngredientGroups.Select(group => group.Lines.Single()))
            .IsEquivalentTo(["1 cup lentils", "2 tbsp tahini", "1 handful parsley", "1 lemon"]);
        await Assert.That(recipe.Ingredients.Count).IsEqualTo(4);
    }

    [Test]
    [Arguments("1. Mix.\n2. Bake.")]
    [Arguments("1) Mix.\n2) Bake.")]
    [Arguments("Step 1: Mix.\nStep 2: Bake.")]
    [Arguments("Step 1\nMix.\nStep 2\nBake.")]
    [Arguments("Mix.\nBake.")]
    [Arguments("- Mix.\n- Bake.")]
    public async Task Step_numbers_and_bullets_are_stripped_and_each_line_is_a_step(string method)
    {
        var recipe = PastedTextReader.Read(
            $"Flatbread\nIngredients\n2 cups flour\nMethod\n{method}"
        );

        await Assert.That(recipe.Steps).IsEquivalentTo(["Mix.", "Bake."]);
    }

    [Test]
    public async Task When_blank_lines_separate_the_steps_the_lines_of_one_step_are_joined()
    {
        var recipe = PastedTextReader.Read(
            """
            Flatbread
            Ingredients
            2 cups flour
            Method
            Mix the flour
            with the water.

            Rest it for
            ten minutes.
            """
        );

        await Assert
            .That(recipe.Steps)
            .IsEquivalentTo(["Mix the flour with the water.", "Rest it for ten minutes."]);
    }

    [Test]
    public async Task A_numbered_step_wrapped_over_lines_is_one_step()
    {
        var recipe = PastedTextReader.Read(
            "Flatbread\nIngredients\n2 cups flour\nMethod\n1. Mix the flour\nwith the water.\n2. Bake."
        );

        await Assert.That(recipe.Steps).IsEquivalentTo(["Mix the flour with the water.", "Bake."]);
    }

    [Test]
    public async Task An_amount_with_a_decimal_point_at_the_start_of_a_step_is_not_a_step_number()
    {
        var recipe = PastedTextReader.Read(
            "Flatbread\nIngredients\n2 cups flour\nMethod\n1.5 cups of water go in next.\n2 minutes later, bake."
        );

        await Assert
            .That(recipe.Steps)
            .IsEquivalentTo(["1.5 cups of water go in next.", "2 minutes later, bake."]);
    }

    [Test]
    public async Task A_notes_heading_gives_notes_and_a_heading_before_the_ingredients_gives_a_description()
    {
        var recipe = PastedTextReader.Read(
            """
            Smoky Lentil Stew
            A pot that feeds four.
            Ingredients
            1 cup lentils
            Method
            Cook.
            Tips
            - It keeps for three days.
            Serve with bread.
            """
        );

        await Assert
            .That(recipe.Notes)
            .IsEquivalentTo(["It keeps for three days.", "Serve with bread."]);
        await Assert.That(recipe.Description).IsEqualTo("A pot that feeds four.");
        await Assert.That(recipe.Steps).IsEquivalentTo(["Cook."]);
    }

    [Test]
    public async Task The_method_may_come_before_the_ingredients()
    {
        var recipe = PastedTextReader.Read("Flatbread\nMethod\nMix.\nIngredients\n2 cups flour");

        await Assert.That(recipe.Steps).IsEquivalentTo(["Mix."]);
        await Assert.That(recipe.Ingredients).IsEquivalentTo(["2 cups flour"]);
    }

    [Test]
    public async Task Ingredients_with_no_method_heading_are_not_unsplit_and_leave_the_steps_for_the_member_or_a_model()
    {
        var recipe = PastedTextReader.Read("Flatbread\nIngredients\n2 cups flour\n1 cup water");

        await Assert.That(recipe.Unsplit).IsFalse();
        await Assert.That(recipe.Ingredients.Count).IsEqualTo(2);
        await Assert.That(recipe.Steps).IsEmpty();
    }

    [Test]
    public async Task Text_with_neither_heading_keeps_the_first_line_as_the_title_and_all_the_rest_as_one_step_with_nothing_lost()
    {
        const string rest =
            "Mix two cups of flour with a cup of yogurt.\n\nRest it, then roll it out.\nTip: 2 tsp salt.";
        var recipe = PastedTextReader.Read($"Flatbread\n{rest}\n");

        await Assert.That(recipe.Unsplit).IsTrue();
        await Assert.That(recipe.Title).IsEqualTo("Flatbread");
        await Assert.That(recipe.Ingredients).IsEmpty();
        await Assert.That(recipe.StepSections.Single().Steps.Single()).IsEqualTo(rest);
    }

    [Test]
    public async Task A_single_line_with_no_headings_is_the_block_and_has_no_title()
    {
        var recipe = PastedTextReader.Read("Mix flour and yogurt, rest, roll out and fry.");

        await Assert.That(recipe.Unsplit).IsTrue();
        await Assert.That(recipe.Title).IsNull();
        await Assert
            .That(recipe.Steps)
            .IsEquivalentTo(["Mix flour and yogurt, rest, roll out and fry."]);
    }

    [Test]
    public async Task An_over_long_first_line_is_not_taken_as_a_title()
    {
        var first = new string('x', 201);
        var recipe = PastedTextReader.Read($"{first}\nsecond line");

        await Assert.That(recipe.Title).IsNull();
        await Assert.That(recipe.Steps).IsEquivalentTo([$"{first}\nsecond line"]);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments(" \n\t\r\n ")]
    [Arguments("Ingredients")]
    [Arguments("Method:\n")]
    public async Task Empty_or_heading_only_text_reads_without_throwing_and_gives_no_draft(
        string? text
    )
    {
        var recipe = PastedTextReader.Read(text);

        await Assert.That(ImportDraft.From(recipe)).IsNull();
    }

    [Test]
    public async Task Ingredient_lines_become_draft_lines_through_the_kitchen_parser_and_the_text_stays_as_pasted()
    {
        var draft = ImportDraft.From(PastedTextReader.Read(Stew))!;

        var lentils = draft.IngredientGroups.Single().Lines[0];
        await Assert.That(lentils.Text).IsEqualTo("1½ cups brown lentils, rinsed");
        await Assert.That(lentils.Food).IsEqualTo("brown lentils");
        await Assert.That((long)lentils.Quantity!.Lo.Numerator).IsEqualTo(3);
        await Assert.That((long)lentils.Quantity!.Lo.Denominator).IsEqualTo(2);
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.PastedText);
    }

    [Test]
    public async Task Text_is_normalised_to_unix_line_endings_and_refused_when_blank_or_too_long()
    {
        await Assert.That(ImportRules.ParseText("a\r\nb\rc")).IsEqualTo("a\nb\nc");
        await Assert.That(ImportRules.ParseText("  \n ")).IsNull();
        await Assert.That(ImportRules.ParseText(null)).IsNull();
        await Assert
            .That(ImportRules.ParseText(new string('a', ImportRules.TextMaxLength)))
            .IsNotNull();
        await Assert
            .That(ImportRules.ParseText(new string('a', ImportRules.TextMaxLength + 1)))
            .IsNull();
    }
}
