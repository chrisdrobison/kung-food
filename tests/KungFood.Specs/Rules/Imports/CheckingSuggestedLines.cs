using KungFood.Domain.Imports;
using KungFood.Kitchen;

namespace KungFood.Specs.Rules.Imports;

public class CheckingSuggestedLines
{
    private static IngredientLineAnswer CreateLineAnswer(
        string? amount = null,
        string? amountTo = null,
        string? unit = null,
        string? food = "flour",
        string? note = null,
        int index = 0
    ) => new(index, amount, amountTo, unit, food, note);

    [Test]
    public async Task An_answer_copied_from_the_line_becomes_a_read_line_marked_as_suggested_with_the_pages_text_kept()
    {
        const string source = "– 2 cups flour, sifted";

        var line = LineSuggestions.Check(
            source,
            CreateLineAnswer(amount: "2", unit: "cups", food: "flour", note: "sifted")
        );

        await Assert.That(line).IsNotNull();
        await Assert.That(line!.Text).IsEqualTo(source);
        await Assert.That(line.SuggestedByAi).IsTrue();
        await Assert.That(line.Unsure).IsFalse();
        await Assert.That(line.Quantity).IsEqualTo(Quantity.Exact(new Rational(2), Unit.Cup));
        await Assert.That(line.Food).IsEqualTo("flour");
        await Assert.That(line.Note).IsEqualTo("sifted");
    }

    [Test]
    public async Task A_mixed_number_a_glyph_a_decimal_and_a_range_are_read_by_the_kitchen_engine_not_by_the_model()
    {
        var mixed = LineSuggestions.Check(
            "– 1 1/2 cups flour",
            CreateLineAnswer("1 1/2", null, "cups")
        );
        var glyph = LineSuggestions.Check("– ½ cup flour", CreateLineAnswer("½", null, "cup"));
        var decimalAmount = LineSuggestions.Check(
            "– 2.5 kg flour",
            CreateLineAnswer("2.5", null, "kg")
        );
        var range = LineSuggestions.Check("– 2-3 cups flour", CreateLineAnswer("2", "3", "cups"));

        await Assert.That(mixed!.Quantity!.Lo).IsEqualTo(new Rational(3, 2));
        await Assert.That(glyph!.Quantity!.Lo).IsEqualTo(new Rational(1, 2));
        await Assert.That(decimalAmount!.Quantity!.Lo).IsEqualTo(new Rational(5, 2));
        await Assert.That(range!.Quantity!.Kind).IsEqualTo(QuantityKind.Range);
        await Assert.That(range.Quantity.Lo).IsEqualTo(new Rational(2));
        await Assert.That(range.Quantity.Hi).IsEqualTo(new Rational(3));
    }

    [Test]
    public async Task A_line_with_no_amount_is_read_with_no_quantity()
    {
        var line = LineSuggestions.Check(
            "– salt to taste",
            CreateLineAnswer(food: "salt", note: "to taste")
        );

        await Assert.That(line!.Quantity).IsNull();
        await Assert.That(line.Food).IsEqualTo("salt");
        await Assert.That(line.Note).IsEqualTo("to taste");
    }

    [Test]
    public async Task Typographic_quotes_dashes_case_and_spacing_do_not_hide_a_food_that_is_in_the_line()
    {
        var line = LineSuggestions.Check(
            "– 2 cups “00”  FLOUR",
            CreateLineAnswer("2", null, "cups", "\"00\" flour")
        );

        await Assert.That(line).IsNotNull();
    }

    [Test]
    [Arguments("– 1 1/2 cups flour", "1", "a number that is only a part of the amount")]
    [Arguments("– 1 1/2 cups flour", "1/2", "the fraction of a mixed number")]
    [Arguments("– 1 1/2 cups flour", "1 1/2 1 1/2", "a doubled amount")]
    [Arguments("– 1 1/2 cups flour", "11/2", "digits run together")]
    [Arguments("– 1 1/2 cups flour", "3", "a number that is not in the line")]
    [Arguments("– 1 1/2 cups flour", "3/2", "the same value written another way")]
    [Arguments("– 2 cups flour", "two", "a number written as a word")]
    [Arguments("– 2 cups flour", "2 cups", "an amount with its unit")]
    [Arguments("– 2 cups flour", "1/0", "a fraction with a zero denominator")]
    [Arguments("– 1/2 cup milk", "0.5", "a decimal the line does not have")]
    [Arguments("– ½ cup milk", "1/2", "a fraction the line writes as a glyph")]
    public async Task An_amount_that_is_not_one_of_the_numbers_written_in_the_line_rejects_the_answer(
        string source,
        string amount,
        string because
    )
    {
        var line = LineSuggestions.Check(
            source,
            CreateLineAnswer(amount, null, null, source.Contains("milk") ? "milk" : "flour")
        );

        await Assert.That(line).IsNull().Because(because);
    }

    [Test]
    public async Task A_number_from_another_line_is_rejected()
    {
        var line = LineSuggestions.Check("– cups of flour", CreateLineAnswer("4", null, "cups"));

        await Assert.That(line).IsNull();
    }

    [Test]
    public async Task A_number_that_does_not_fit_the_recipe_endpoints_is_rejected()
    {
        const string huge = "99999999999999999999";

        var line = LineSuggestions.Check(
            $"– {huge} cups flour",
            CreateLineAnswer(huge, null, "cups")
        );

        await Assert.That(line).IsNull();
    }

    [Test]
    [Arguments("– 2 cups flour", "flour and sugar", "a food that adds one")]
    [Arguments("– 2 cups flour", "butter", "a food that is not in the line")]
    [Arguments("– 2 cups flour", "", "no food")]
    [Arguments("– 2 cups flour", null, "no food at all")]
    [Arguments("– 2 cups flour", "2", "a food that is a number")]
    public async Task A_food_that_is_not_in_the_line_rejects_the_answer(
        string source,
        string? food,
        string because
    )
    {
        var line = LineSuggestions.Check(source, CreateLineAnswer("2", null, "cups", food));

        await Assert.That(line).IsNull().Because(because);
    }

    [Test]
    public async Task A_note_that_is_not_in_the_line_rejects_the_answer()
    {
        var line = LineSuggestions.Check(
            "– 2 cups flour",
            CreateLineAnswer("2", null, "cups", "flour", "sifted")
        );

        await Assert.That(line).IsNull();
    }

    [Test]
    public async Task A_unit_the_engine_does_not_know_or_the_line_does_not_have_rejects_the_answer()
    {
        var unknown = LineSuggestions.Check(
            "– 2 pinches salt",
            CreateLineAnswer("2", null, "pinches", "salt")
        );
        var absent = LineSuggestions.Check("– 2 eggs", CreateLineAnswer("2", null, "cups", "eggs"));
        var spelledDifferently = LineSuggestions.Check(
            "– 2 tbsp flour",
            CreateLineAnswer("2", null, "tablespoons", "flour")
        );

        await Assert.That(unknown).IsNull();
        await Assert.That(absent).IsNull();
        await Assert.That(spelledDifferently).IsNull();
    }

    [Test]
    public async Task A_one_letter_unit_keeps_its_case_so_a_teaspoon_is_not_read_as_a_tablespoon()
    {
        var teaspoon = LineSuggestions.Check(
            "– 1 t salt",
            CreateLineAnswer("1", null, "t", "salt")
        );
        var wrongCase = LineSuggestions.Check(
            "– 1 t salt",
            CreateLineAnswer("1", null, "T", "salt")
        );

        await Assert.That(teaspoon!.Quantity!.Unit).IsEqualTo(Unit.Teaspoon);
        await Assert.That(wrongCase).IsNull();
    }

    [Test]
    [Arguments(null, "3", null, "an upper amount with no amount")]
    [Arguments(null, null, "cups", "a unit with no amount")]
    [Arguments("3", "2", "cups", "a range that runs backwards")]
    [Arguments("2", "4", "cups", "an upper amount that is not in the line")]
    public async Task Pieces_that_do_not_fit_together_reject_the_answer(
        string? amount,
        string? amountTo,
        string? unit,
        string because
    )
    {
        var line = LineSuggestions.Check(
            "– 2-3 cups flour",
            CreateLineAnswer(amount, amountTo, unit)
        );

        await Assert.That(line).IsNull().Because(because);
    }

    private static ImportDraft CreateDraft(params string[][] groups) =>
        new()
        {
            IngredientGroups =
            [
                .. groups.Select(lines => new ImportDraftIngredientGroup(
                    null,
                    [.. lines.Select(ImportDraftLine.From)]
                )),
            ],
            Method = ExtractionSource.JsonLd,
            Completeness = new CompletenessScore(true, true, true, false),
        };

    private static IEnumerable<ImportDraftLine> GetDraftLines(ImportDraft draft) =>
        draft.IngredientGroups.SelectMany(group => group.Lines);

    [Test]
    public async Task A_doubtful_line_is_asked_beside_the_unsure_ones_and_a_plain_one_is_not()
    {
        var draft = CreateDraft([
            "juice of ½ lemon",
            "a good handful of parsley",
            "– 2 cups flour",
        ]);

        var asked = LineSuggestions.SelectLinesToAsk(draft);

        await Assert.That(asked.Select(line => line.Index)).IsEquivalentTo([0, 2]);
    }

    [Test]
    public async Task A_passing_answer_replaces_a_doubtful_line_which_is_then_suggested_and_no_longer_doubtful()
    {
        var draft = CreateDraft(["juice of ½ lemon"]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer("½", null, null, "lemon", "juice of", index: 0),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        var line = GetDraftLines(applied).Single();
        await Assert.That(line.SuggestedByAi).IsTrue();
        await Assert.That(line.Doubtful).IsFalse();
        await Assert.That(line.Quantity).IsEqualTo(Quantity.Exact(new Rational(1, 2)));
        await Assert.That(line.Food).IsEqualTo("lemon");
        await Assert.That(applied.AiModels).IsEquivalentTo(["a-model"]);
    }

    [Test]
    public async Task A_failing_answer_leaves_a_doubtful_line_as_the_parser_read_it_and_still_doubtful()
    {
        var draft = CreateDraft(["juice of ½ lemon"]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer("1", null, null, "lemon", "juice of", index: 0),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        await Assert.That(applied).IsEqualTo(draft);
        await Assert.That(GetDraftLines(applied).Single().Doubtful).IsTrue();
    }

    [Test]
    [Arguments("juice of ½ lemon", "½", "juice of ½ lemon")]
    [Arguments("Zest of 1 lemon, finely grated", "1", "Zest of 1 lemon")]
    public async Task An_answer_whose_food_still_holds_its_amount_is_refused(
        string text,
        string amount,
        string food
    )
    {
        var draft = CreateDraft([text]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer(amount, null, null, food, null, index: 0),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        await Assert.That(applied).IsEqualTo(draft);
    }

    [Test]
    [Arguments("2 cups 00 flour, sifted", "2", "cups", "00 flour", "sifted")]
    [Arguments("1 tsp 7-spice mix", "1", "tsp", "7-spice mix", null)]
    public async Task An_answer_that_reads_a_doubtful_line_as_the_parser_did_changes_nothing_and_adds_no_AI_mark(
        string text,
        string amount,
        string unit,
        string food,
        string? note
    )
    {
        var draft = CreateDraft([text]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer(amount, null, unit, food, note, index: 0),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        await Assert.That(applied).IsEqualTo(draft);
        await Assert.That(applied.AiModels).IsEmpty();
    }

    [Test]
    public async Task Only_the_unsure_lines_are_asked_numbered_by_their_place_among_all_the_lines_across_groups()
    {
        var draft = CreateDraft(["2 eggs", "– 2 cups flour"], ["1 cup milk", "– 3 tbsp butter"]);

        var asked = LineSuggestions.SelectLinesToAsk(draft);

        await Assert.That(asked.Select(line => line.Index)).IsEquivalentTo([1, 3]);
        await Assert
            .That(asked.Select(line => line.Text))
            .IsEquivalentTo(["– 2 cups flour", "– 3 tbsp butter"]);
    }

    [Test]
    public async Task No_more_than_the_limit_is_asked_and_a_very_long_line_is_never_sent()
    {
        var many = Enumerable.Range(0, 80).Select(n => $"– {n + 1} cups flour").ToArray();
        var draft = CreateDraft([.. many, "– " + new string('x', LineSuggestions.MaxLineLength)]);

        var asked = LineSuggestions.SelectLinesToAsk(draft);

        await Assert.That(asked.Count).IsEqualTo(LineSuggestions.MaxLines);
        await Assert
            .That(asked.Max(line => line.Text.Length))
            .IsLessThanOrEqualTo(LineSuggestions.MaxLineLength);
    }

    [Test]
    public async Task Answers_that_pass_replace_their_lines_in_place_and_name_the_model()
    {
        var draft = CreateDraft(["2 eggs"], ["– 2 cups flour", "– 1 stick butter"]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer("2", null, "cups", "flour", index: 1),
            CreateLineAnswer("1", null, null, "butter", index: 2),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        var lines = GetDraftLines(applied).ToList();
        await Assert.That(lines[0]).IsEqualTo(GetDraftLines(draft).First());
        await Assert.That(lines[1].SuggestedByAi).IsTrue();
        await Assert.That(lines[1].Quantity).IsEqualTo(Quantity.Exact(new Rational(2), Unit.Cup));
        await Assert.That(lines[2].SuggestedByAi).IsTrue();
        await Assert.That(lines[2].Quantity).IsEqualTo(Quantity.Exact(new Rational(1)));
        await Assert.That(applied.AiModels).IsEquivalentTo(["a-model"]);
        await Assert.That(applied.HasAiMarks).IsTrue();
    }

    [Test]
    public async Task A_failing_answer_leaves_its_line_exactly_as_it_was_beside_a_passing_one()
    {
        var draft = CreateDraft(["– 2 cups flour", "– 3 tbsp butter"]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer("2", null, "cups", "flour", index: 0),
            CreateLineAnswer("30", null, "tbsp", "butter", index: 1),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        var lines = GetDraftLines(applied).ToList();
        await Assert.That(lines[0].SuggestedByAi).IsTrue();
        await Assert.That(lines[1]).IsEqualTo(GetDraftLines(draft).Last());
        await Assert.That(lines[1].Unsure).IsTrue();
    }

    [Test]
    public async Task An_answer_for_a_line_that_was_not_asked_changes_nothing_even_when_it_would_pass()
    {
        var draft = CreateDraft(["2 eggs", "– 2 cups flour"]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer("2", null, null, "eggs", index: 0),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        await Assert.That(applied).IsEqualTo(draft);
        await Assert.That(applied.AiModels).IsEmpty();
    }

    [Test]
    public async Task An_index_answered_twice_is_not_trusted_either_time()
    {
        var draft = CreateDraft(["– 2 cups flour"]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer("2", null, "cups", "flour", index: 0),
            CreateLineAnswer("2", null, "cups", "flour", index: 0),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        await Assert.That(applied).IsEqualTo(draft);
    }

    [Test]
    public async Task More_answers_than_lines_and_indexes_out_of_range_are_ignored()
    {
        var draft = CreateDraft(["– 2 cups flour"]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer("2", null, "cups", "flour", index: 7),
            CreateLineAnswer("2", null, "cups", "flour", index: -1),
            CreateLineAnswer("2", null, "cups", "flour", index: 0),
            CreateLineAnswer("2", null, "cups", "flour", index: int.MaxValue),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        await Assert.That(GetDraftLines(applied).Single().SuggestedByAi).IsTrue();
        await Assert.That(GetDraftLines(applied).Count()).IsEqualTo(1);
    }

    [Test]
    public async Task An_answer_that_only_passes_by_borrowing_from_another_line_is_rejected()
    {
        var draft = CreateDraft(["– cups of flour", "– 4 eggs"]);
        var asked = LineSuggestions.SelectLinesToAsk(draft);
        var answer = new IngredientLinesAnswer([
            CreateLineAnswer("4", null, "cups", "flour", index: 0),
        ]);

        var applied = LineSuggestions.Apply(draft, asked, answer, "a-model");

        await Assert.That(applied).IsEqualTo(draft);
    }

    [Test]
    public async Task An_answer_with_no_lines_changes_nothing()
    {
        var draft = CreateDraft(["– 2 cups flour"]);

        var applied = LineSuggestions.Apply(
            draft,
            LineSuggestions.SelectLinesToAsk(draft),
            new IngredientLinesAnswer(null),
            "a-model"
        );

        await Assert.That(applied).IsEqualTo(draft);
    }
}
