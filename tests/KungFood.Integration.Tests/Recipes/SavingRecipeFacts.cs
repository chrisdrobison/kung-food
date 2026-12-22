using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Recipes.RecipeHistoryScenes;

namespace KungFood.Integration.Tests.Recipes;

public class SavingRecipeFacts
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static readonly YieldInput SixServings = new(6, 1, null, null, "servings");

    private RecipeFactsInput CreateFacts(
        YieldInput? yield = null,
        int? prep = null,
        int? cook = null,
        int? total = null,
        params string[] notes
    ) => new(yield, prep, cook, total, notes);

    private Task<Result<Recipe>> Create(Caller who, RecipeFactsInput? facts) =>
        App.Send<Result<Recipe>>(new CreateRecipe(who, "Chili", [], [], Facts: facts));

    private Task<Result<Recipe>> Change(Caller who, Recipe current, RecipeFactsInput? facts) =>
        App.Send<Result<Recipe>>(
            new UpdateRecipe(who, current.Id, current.Version, "Chili", [], [], facts)
        );

    private async Task<IReadOnlyList<RecipeChange>> Compare(
        Caller who,
        Recipe recipe,
        int from,
        int to
    ) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(who, recipe.Id, from, to)
            )
        ).Value;

    [Test]
    public async Task A_recipe_made_without_them_has_none()
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await Create(sam, null);

        await Assert.That(made.Value.Yield).IsNull();
        await Assert.That(made.Value.PrepMinutes).IsNull();
        await Assert.That(made.Value.CookMinutes).IsNull();
        await Assert.That(made.Value.TotalMinutes).IsNull();
        await Assert.That(made.Value.Notes).IsEmpty();
    }

    [Test]
    public async Task A_yield_with_words_only_is_kept_and_a_yield_with_nothing_is_none()
    {
        var sam = await App.CreateHouseholdAsync();

        var words = await Create(
            sam,
            CreateFacts(new YieldInput(null, null, null, null, " one 9-inch pie "))
        );
        var empty = await Create(sam, CreateFacts(new YieldInput(null, null, null, null, "  ")));

        await Assert
            .That(words.Value.Yield)
            .IsEqualTo(new RecipeYield(null, null, "one 9-inch pie"));
        await Assert.That(empty.Value.Yield).IsNull();
    }

    [Test]
    public async Task A_yield_may_be_a_range()
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await Create(sam, CreateFacts(new YieldInput(4, 1, 6, 1, "servings")));

        await Assert
            .That(made.Value.Yield)
            .IsEqualTo(new RecipeYield(new Rational(4), new Rational(6), "servings"));
    }

    [Test]
    [Arguments(0L, 1L, null, null, "yield.amount")]
    [Arguments(-1L, 1L, null, null, "yield.amount")]
    [Arguments(6L, 0L, null, null, "yield.amount")]
    [Arguments(6L, null, null, null, "yield.amount")]
    [Arguments(100001L, 1L, null, null, "yield.amount")]
    [Arguments(null, null, 6L, 1L, "yield.amountTo")]
    [Arguments(6L, 1L, 6L, 1L, "yield.amountTo")]
    [Arguments(6L, 1L, 4L, 1L, "yield.amountTo")]
    [Arguments(6L, 1L, 8L, 0L, "yield.amountTo")]
    public async Task A_yield_amount_that_is_not_above_zero_or_not_a_fraction_or_a_bad_range_is_refused(
        long? numerator,
        long? denominator,
        long? numeratorTo,
        long? denominatorTo,
        string field
    )
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await Create(
            sam,
            CreateFacts(
                new YieldInput(numerator, denominator, numeratorTo, denominatorTo, "servings")
            )
        );

        await Assert.That(made.IsFailed).IsTrue();
        await Assert.That(made.Errors.Single()).IsTypeOf<RecipeInvalid>();
        await Assert.That(((RecipeInvalid)made.Errors.Single()).Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_yield_unit_over_sixty_characters_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await Create(
            sam,
            CreateFacts(new YieldInput(6, 1, null, null, new string('x', 61)))
        );

        await Assert.That(((RecipeInvalid)made.Errors.Single()).Field).IsEqualTo("yield.unit");
    }

    [Test]
    [Arguments(0, null, null, "prepMinutes")]
    [Arguments(null, -5, null, "cookMinutes")]
    [Arguments(null, null, 10081, "totalMinutes")]
    public async Task A_time_outside_one_minute_to_a_week_is_refused(
        int? prep,
        int? cook,
        int? total,
        string field
    )
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await Create(sam, CreateFacts(null, prep, cook, total));

        await Assert.That(((RecipeInvalid)made.Errors.Single()).Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_week_and_a_minute_are_the_edges_of_a_time()
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await Create(sam, CreateFacts(null, 1, 10080, null));

        await Assert.That(made.IsSuccess).IsTrue();
    }

    [Test]
    public async Task More_than_twenty_notes_or_a_note_over_two_thousand_characters_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();

        var many = await Create(
            sam,
            new RecipeFactsInput(Notes: [.. Enumerable.Range(0, 21).Select(i => $"Note {i}")])
        );
        var long_ = await Create(sam, new RecipeFactsInput(Notes: ["fine", new string('n', 2001)]));
        var edge = await Create(
            sam,
            new RecipeFactsInput(
                Notes: [.. Enumerable.Range(0, 20).Select(_ => new string('n', 2000))]
            )
        );

        await Assert.That(((RecipeInvalid)many.Errors.Single()).Field).IsEqualTo("notes");
        await Assert.That(((RecipeInvalid)long_.Errors.Single()).Field).IsEqualTo("notes[1]");
        await Assert.That(edge.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Empty_notes_are_dropped_before_they_are_counted()
    {
        var sam = await App.CreateHouseholdAsync();
        var notes = Enumerable.Range(0, 20).Select(i => $"Note {i}").Concat(["", "  "]);

        var made = await Create(sam, new RecipeFactsInput(Notes: [.. notes]));

        await Assert.That(made.Value.Notes.Count).IsEqualTo(20);
    }

    [Test]
    public async Task An_update_replaces_the_facts_and_one_that_leaves_them_out_removes_them()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = (await Create(sam, CreateFacts(SixServings, 10, 20, 30, "Hot."))).Value;

        var changed = (
            await Change(
                sam,
                made,
                CreateFacts(
                    new YieldInput(8, 1, null, null, "servings"),
                    null,
                    25,
                    null,
                    "Hot.",
                    "Spicy."
                )
            )
        ).Value;
        var cleared = (await Change(sam, changed, null)).Value;

        await Assert.That(changed.Yield!.Amount).IsEqualTo(new Rational(8));
        await Assert.That(changed.PrepMinutes).IsNull();
        await Assert.That(changed.CookMinutes).IsEqualTo(25);
        await Assert.That(changed.Notes).IsEquivalentTo(["Hot.", "Spicy."]);
        await Assert.That(cleared.Yield).IsNull();
        await Assert.That(cleared.CookMinutes).IsNull();
        await Assert.That(cleared.Notes).IsEmpty();
    }

    [Test]
    public async Task A_refused_update_leaves_the_stored_facts_alone()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = (await Create(sam, CreateFacts(SixServings, 10))).Value;

        var refused = await Change(sam, made, CreateFacts(SixServings, 0));

        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, made.Id))).Value;
        await Assert.That(refused.IsFailed).IsTrue();
        await Assert.That(read.Version).IsEqualTo(1);
        await Assert.That(read.PrepMinutes).IsEqualTo(10);
    }

    [Test]
    public async Task History_tells_a_changed_yield_added_and_removed_times_and_noted_notes()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = (
            await Create(sam, CreateFacts(SixServings, 10, null, 50, "Keep.", "Old tip.", "Stays."))
        ).Value;
        await Change(
            sam,
            first,
            CreateFacts(
                new YieldInput(8, 1, null, null, "servings"),
                null,
                30,
                50,
                "Keep.",
                "New tip.",
                "Stays.",
                "Another."
            )
        );

        var changes = await Compare(sam, first, 1, 2);

        var yield = changes.OfType<YieldChanged>().Single();
        await Assert.That(yield.From!.Amount).IsEqualTo(new Rational(6));
        await Assert.That(yield.To!.Amount).IsEqualTo(new Rational(8));
        var times = changes.OfType<TimeChanged>().ToList();
        await Assert
            .That(times.Select(t => (t.Time, t.FromMinutes, t.ToMinutes)))
            .IsEquivalentTo([
                (RecipeTime.Prep, (int?)10, (int?)null),
                (RecipeTime.Cook, (int?)null, (int?)30),
            ]);
        await Assert
            .That(changes.OfType<NoteChanged>().Single())
            .IsEqualTo(new NoteChanged("Old tip.", "New tip."));
        await Assert.That(changes.OfType<NoteAdded>().Single().Text).IsEqualTo("Another.");
        await Assert.That(changes.OfType<NoteRemoved>()).IsEmpty();
    }

    [Test]
    public async Task Reordering_notes_is_told_as_a_reorder()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = (await Create(sam, CreateFacts(null, null, null, null, "One.", "Two."))).Value;
        await Change(sam, first, CreateFacts(null, null, null, null, "Two.", "One."));

        var changes = await Compare(sam, first, 1, 2);

        await Assert
            .That(changes.Single())
            .IsEqualTo(new RecipePartsReordered(RecipePart.Notes, null, null));
    }
}
