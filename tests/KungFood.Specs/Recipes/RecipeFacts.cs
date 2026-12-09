using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Recipes.RecipeHistoryFixtures;

namespace KungFood.Specs.Recipes;

public class RecipeFacts
{
    private static readonly YieldDraft SixServings = new(6, 1, null, null, "servings");

    private static RecipeFactsDraft Facts(
        YieldDraft? yield = null,
        int? prep = null,
        int? cook = null,
        int? total = null,
        params string[] notes
    ) => new(yield, prep, cook, total, notes);

    private static Task<Result<Recipe>> Create(
        SpecSystem system,
        SignedUpAccount who,
        RecipeFactsDraft? facts
    ) => system.Send<Result<Recipe>>(new CreateRecipe(who.Caller, "Chili", [], [], Facts: facts));

    private static Task<Result<Recipe>> Change(
        SpecSystem system,
        SignedUpAccount who,
        Recipe current,
        RecipeFactsDraft? facts
    ) =>
        system.Send<Result<Recipe>>(
            new UpdateRecipe(who.Caller, current.Id, current.Version, "Chili", [], [], facts)
        );

    private static async Task<IReadOnlyList<RecipeChange>> Compare(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        int from,
        int to
    ) =>
        (
            await system.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(who.Caller, recipe.Id, from, to)
            )
        ).Value;

    [Test]
    public async Task A_recipe_made_with_a_yield_times_and_notes_reads_them_back_exactly()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await Create(
            system,
            sam,
            Facts(
                new YieldDraft(3, 2, null, null, "dozen"),
                10,
                30,
                40,
                " Better the next day. ",
                "",
                "Freezes well."
            )
        );

        var read = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Value.Id))
        ).Value;
        await Assert.That(read.Yield).IsEqualTo(new RecipeYield(new Rational(3, 2), null, "dozen"));
        await Assert.That(read.PrepMinutes).IsEqualTo(10);
        await Assert.That(read.CookMinutes).IsEqualTo(30);
        await Assert.That(read.TotalMinutes).IsEqualTo(40);
        await Assert.That(read.Notes).IsEquivalentTo(["Better the next day.", "Freezes well."]);
    }

    [Test]
    public async Task A_recipe_made_without_them_has_none()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await Create(system, sam, null);

        await Assert.That(made.Value.Yield).IsNull();
        await Assert.That(made.Value.PrepMinutes).IsNull();
        await Assert.That(made.Value.CookMinutes).IsNull();
        await Assert.That(made.Value.TotalMinutes).IsNull();
        await Assert.That(made.Value.Notes).IsEmpty();
    }

    [Test]
    public async Task A_yield_with_words_only_is_kept_and_a_yield_with_nothing_is_none()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var words = await Create(
            system,
            sam,
            Facts(new YieldDraft(null, null, null, null, " one 9-inch pie "))
        );
        var empty = await Create(system, sam, Facts(new YieldDraft(null, null, null, null, "  ")));

        await Assert
            .That(words.Value.Yield)
            .IsEqualTo(new RecipeYield(null, null, "one 9-inch pie"));
        await Assert.That(empty.Value.Yield).IsNull();
    }

    [Test]
    public async Task A_yield_may_be_a_range()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await Create(system, sam, Facts(new YieldDraft(4, 1, 6, 1, "servings")));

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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await Create(
            system,
            sam,
            Facts(new YieldDraft(numerator, denominator, numeratorTo, denominatorTo, "servings"))
        );

        await Assert.That(made.IsFailed).IsTrue();
        await Assert.That(made.Errors.Single()).IsTypeOf<RecipeInvalid>();
        await Assert.That(((RecipeInvalid)made.Errors.Single()).Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_yield_unit_over_sixty_characters_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await Create(
            system,
            sam,
            Facts(new YieldDraft(6, 1, null, null, new string('x', 61)))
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await Create(system, sam, Facts(null, prep, cook, total));

        await Assert.That(((RecipeInvalid)made.Errors.Single()).Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_week_and_a_minute_are_the_edges_of_a_time()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var made = await Create(system, sam, Facts(null, 1, 10080, null));

        await Assert.That(made.IsSuccess).IsTrue();
    }

    [Test]
    public async Task More_than_twenty_notes_or_a_note_over_two_thousand_characters_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var many = await Create(
            system,
            sam,
            new RecipeFactsDraft(Notes: [.. Enumerable.Range(0, 21).Select(i => $"Note {i}")])
        );
        var long_ = await Create(
            system,
            sam,
            new RecipeFactsDraft(Notes: ["fine", new string('n', 2001)])
        );
        var edge = await Create(
            system,
            sam,
            new RecipeFactsDraft(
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var notes = Enumerable.Range(0, 20).Select(i => $"Note {i}").Concat(["", "  "]);

        var made = await Create(system, sam, new RecipeFactsDraft(Notes: [.. notes]));

        await Assert.That(made.Value.Notes.Count).IsEqualTo(20);
    }

    [Test]
    public async Task An_update_replaces_the_facts_and_one_that_leaves_them_out_removes_them()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = (await Create(system, sam, Facts(SixServings, 10, 20, 30, "Hot."))).Value;

        var changed = (
            await Change(
                system,
                sam,
                made,
                Facts(
                    new YieldDraft(8, 1, null, null, "servings"),
                    null,
                    25,
                    null,
                    "Hot.",
                    "Spicy."
                )
            )
        ).Value;
        var cleared = (await Change(system, sam, changed, null)).Value;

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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = (await Create(system, sam, Facts(SixServings, 10))).Value;

        var refused = await Change(system, sam, made, Facts(SixServings, 0));

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert.That(refused.IsFailed).IsTrue();
        await Assert.That(read.Version).IsEqualTo(1);
        await Assert.That(read.PrepMinutes).IsEqualTo(10);
    }

    [Test]
    public async Task History_tells_a_changed_yield_added_and_removed_times_and_noted_notes()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = (
            await Create(
                system,
                sam,
                Facts(SixServings, 10, null, 50, "Keep.", "Old tip.", "Stays.")
            )
        ).Value;
        await Change(
            system,
            sam,
            first,
            Facts(
                new YieldDraft(8, 1, null, null, "servings"),
                null,
                30,
                50,
                "Keep.",
                "New tip.",
                "Stays.",
                "Another."
            )
        );

        var changes = await Compare(system, sam, first, 1, 2);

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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = (
            await Create(system, sam, Facts(null, null, null, null, "One.", "Two."))
        ).Value;
        await Change(system, sam, first, Facts(null, null, null, null, "Two.", "One."));

        var changes = await Compare(system, sam, first, 1, 2);

        await Assert
            .That(changes.Single())
            .IsEqualTo(new RecipePartsReordered(RecipePart.Notes, null, null));
    }

    [Test]
    public async Task Restoring_an_earlier_version_brings_back_its_yield_times_and_notes()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = (
            await Create(system, sam, Facts(SixServings, 10, 20, null, "Old note."))
        ).Value;
        var second = (
            await Change(
                system,
                sam,
                first,
                Facts(new YieldDraft(8, 1, null, null, "cookies"), 15, null, 60, "New note.")
            )
        ).Value;

        var restored = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, first.Id, 1, second.Version)
        );

        await Assert.That(restored.IsSuccess).IsTrue();
        await Assert.That(restored.Value.Version).IsEqualTo(3);
        await Assert
            .That(restored.Value.Yield)
            .IsEqualTo(new RecipeYield(new Rational(6), null, "servings"));
        await Assert.That(restored.Value.PrepMinutes).IsEqualTo(10);
        await Assert.That(restored.Value.CookMinutes).IsEqualTo(20);
        await Assert.That(restored.Value.TotalMinutes).IsNull();
        await Assert.That(restored.Value.Notes).IsEquivalentTo(["Old note."]);
    }

    [Test]
    public async Task Another_household_neither_reads_compares_nor_restores_the_facts_of_a_recipe()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var first = (
            await Create(system, sam, Facts(SixServings, 10, null, null, "Secret."))
        ).Value;
        var second = (
            await Change(system, sam, first, Facts(null, null, null, null, "Other."))
        ).Value;

        var read = await system.Send<Result<Recipe>>(new GetRecipe(alex.Caller, first.Id));
        var compared = await system.Send<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(alex.Caller, first.Id, 1, 2)
        );
        var restored = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(alex.Caller, first.Id, 1, second.Version)
        );

        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(compared.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(restored.HasError<NoSuchRecipe>()).IsTrue();
        var still = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, first.Id))).Value;
        await Assert.That(still.Notes).IsEquivalentTo(["Other."]);
        await Assert.That(still.Version).IsEqualTo(2);
    }

    [Test]
    [Arguments(null, null)]
    [Arguments(0L, null)]
    [Arguments(-30L, null)]
    [Arguments(1L, 1)]
    [Arguments(60L, 1)]
    [Arguments(61L, 2)]
    [Arguments(900L, 15)]
    [Arguments(901L, 16)]
    [Arguments(604800L, 10080)]
    [Arguments(604801L, null)]
    public async Task An_imports_seconds_round_up_to_the_next_whole_minute(
        long? seconds,
        int? minutes
    )
    {
        await Assert.That(RecipeRules.MinutesFromSeconds(seconds)).IsEqualTo(minutes);
    }
}
