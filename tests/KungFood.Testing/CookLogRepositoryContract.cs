using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Kitchen;
using KungFood.Repositories;
using TUnit.Assertions.Enums;

namespace KungFood.Testing;

/// <summary>What every <see cref="ICookLogRepository"/> does. The Postgres adapter inherits it.</summary>
public abstract class CookLogRepositoryContract
{
    private static readonly DateTimeOffset Recorded = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Recorder = Guid.NewGuid();
    private static readonly Guid LowestId = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid HighestId = new("ffffffff-ffff-ffff-ffff-ffffffffffff");
    private static readonly Guid LowerId = new("10000000-0000-0000-0000-000000000000");
    private static readonly Guid HigherId = new("f0000000-0000-0000-0000-000000000000");

    protected abstract Task<ICookLogRepository> CreateRepositoryAsync();

    /// <summary>A household the repository can keep entries for.</summary>
    protected abstract Task<Guid> CreateHouseholdAsync();

    /// <summary>Makes a recipe with this id in the household.</summary>
    protected abstract Task AddRecipeAsync(Guid householdId, Guid recipeId);

    /// <summary>Removes the household's recipe, as deleting it does.</summary>
    protected abstract Task RemoveRecipeAsync(Guid householdId, Guid recipeId);

    [Test]
    public async Task A_household_with_no_entries_reads_none_of_every_kind()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(household);

        await Assert.That(await repository.ListAsync(household, recipe)).IsEmpty();
        await Assert.That(await repository.ListAsync(household, Guid.NewGuid())).IsEmpty();
        await Assert.That(await repository.FindAsync(household, recipe, Guid.NewGuid())).IsNull();
        await Assert
            .That(await repository.ListForPlannedMealsAsync(household, [Guid.NewGuid()]))
            .IsEmpty();
        await Assert.That(await repository.ListForPlannedMealsAsync(household, [])).IsEmpty();
        await Assert.That(await repository.ListLastCookedAsync(household)).IsEmpty();
        await Assert.That(await repository.ListRecentVerdictsAsync(household)).IsEmpty();
    }

    [Test]
    public async Task An_entry_is_read_back_with_every_field_and_each_verdict()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(household);
        var (robin, ada, sam, kit) = (
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        var meal = Guid.NewGuid();
        var entry = CreateEntry(
            recipe,
            new DateOnly(2026, 12, 8),
            new Rational(3, 2),
            "Seconds, please",
            new EaterVerdict(robin, "Robin", Verdict.Loved, "Seconds"),
            new EaterVerdict(ada, "Ada", Verdict.Liked, null),
            new EaterVerdict(sam, "Sam", Verdict.Tolerated, null),
            new EaterVerdict(kit, "Kit", Verdict.Refused, "Too spicy")
        ) with
        {
            RecordedAt = Recorded.AddMinutes(7),
            PlannedMealId = meal,
        };

        await repository.AddAsync(household, entry);

        await AssertSameAsync(entry, await repository.FindAsync(household, recipe, entry.Id));
        await AssertSameAsync(entry, (await repository.ListAsync(household, recipe)).Single());
        await AssertSameAsync(
            entry,
            (await repository.ListForPlannedMealsAsync(household, [meal])).Single()
        );
    }

    [Test]
    public async Task Exact_values_and_awkward_text_come_back_unchanged()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(household);
        var eater = Guid.NewGuid();
        var awkward = CreateEntry(
            recipe,
            CookLogRules.EarliestDate,
            new Rational(CookLogRules.ScalePartMax, CookLogRules.ScalePartMax - 17),
            new string('é', CookLogRules.NoteMaxLength),
            new EaterVerdict(
                eater,
                new string('日', EaterRules.NameMaxLength),
                Verdict.Loved,
                new string('ü', CookLogRules.VerdictNoteMaxLength)
            )
        );
        var smallest = CreateEntry(
            recipe,
            new DateOnly(2026, 12, 31),
            new Rational(1, CookLogRules.ScalePartMax),
            "Crème brûlée, \"quoted\", 'single', 100% of _ and \\",
            new EaterVerdict(eater, "Zoë", Verdict.Refused, "")
        );
        var blank = CreateEntry(recipe, new DateOnly(2026, 1, 1), Rational.One, "");
        var none = CreateEntry(recipe, new DateOnly(2026, 1, 2), Rational.One, null);
        foreach (var entry in new[] { awkward, smallest, blank, none })
            await repository.AddAsync(household, entry);

        foreach (var entry in new[] { awkward, smallest, blank, none })
            await AssertSameAsync(entry, await repository.FindAsync(household, recipe, entry.Id));
    }

    [Test]
    public async Task A_recipes_entries_are_its_own_and_an_entry_is_found_only_through_its_recipe()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (stew, soup) = (await CreateRecipeAsync(household), await CreateRecipeAsync(household));
        var ofStew = CreateEntry(stew, new DateOnly(2026, 12, 1), Rational.One, null);
        var alsoOfStew = CreateEntry(stew, new DateOnly(2026, 12, 2), Rational.One, null);
        var ofSoup = CreateEntry(soup, new DateOnly(2026, 12, 3), Rational.One, null);
        foreach (var entry in new[] { ofStew, alsoOfStew, ofSoup })
            await repository.AddAsync(household, entry);

        var listed = await repository.ListAsync(household, stew);

        await Assert.That(listed.Select(e => e.Id)).IsEquivalentTo([ofStew.Id, alsoOfStew.Id]);
        await Assert.That(await repository.FindAsync(household, soup, ofStew.Id)).IsNull();
        await Assert.That(await repository.FindAsync(household, stew, ofSoup.Id)).IsNull();
    }

    [Test]
    public async Task An_entry_for_a_recipe_the_household_lacks_is_not_kept()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var other = await CreateHouseholdAsync();
        var theirs = await CreateRecipeAsync(other);
        var unknown = CreateEntry(Guid.NewGuid(), new DateOnly(2026, 12, 1), Rational.One, null);
        var crossed = CreateEntry(theirs, new DateOnly(2026, 12, 1), Rational.One, null);

        await repository.AddAsync(household, unknown);
        await repository.AddAsync(household, crossed);

        await Assert
            .That(await repository.FindAsync(household, unknown.RecipeId, unknown.Id))
            .IsNull();
        await Assert.That(await repository.FindAsync(household, theirs, crossed.Id)).IsNull();
        await Assert.That(await repository.ListAsync(other, theirs)).IsEmpty();
        await Assert.That(await repository.ListLastCookedAsync(household)).IsEmpty();
    }

    [Test]
    public async Task A_planned_meal_is_answered_by_one_entry_of_a_household_and_a_second_fails()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var other = await CreateHouseholdAsync();
        var (soup, theirs) = (await CreateRecipeAsync(household), await CreateRecipeAsync(other));
        var meal = Guid.NewGuid();
        var first = CreateEntry(soup, new DateOnly(2026, 12, 1), Rational.One, "first") with
        {
            PlannedMealId = meal,
        };
        var second = CreateEntry(soup, new DateOnly(2026, 12, 2), Rational.One, "second") with
        {
            PlannedMealId = meal,
        };
        var elsewhere = CreateEntry(theirs, new DateOnly(2026, 12, 2), Rational.One, "theirs") with
        {
            PlannedMealId = meal,
        };
        await repository.AddAsync(household, first);
        await repository.AddAsync(other, elsewhere);

        await Assert
            .That(async () => await repository.AddAsync(household, second))
            .Throws<Exception>();

        await Assert.That(await repository.FindAsync(household, soup, second.Id)).IsNull();
        await Assert
            .That((await repository.ListForPlannedMealsAsync(household, [meal])).Single().Id)
            .IsEqualTo(first.Id);
        await Assert
            .That((await repository.ListForPlannedMealsAsync(other, [meal])).Single().Id)
            .IsEqualTo(elsewhere.Id);
    }

    [Test]
    public async Task Entries_that_answer_no_planned_meal_can_be_many_and_the_asked_meals_find_only_their_entries()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var soup = await CreateRecipeAsync(household);
        var (mealA, mealB, mealC) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var answeringA = CreateEntry(soup, new DateOnly(2026, 12, 1), Rational.One, null) with
        {
            PlannedMealId = mealA,
        };
        var answeringB = CreateEntry(soup, new DateOnly(2026, 12, 2), Rational.One, null) with
        {
            PlannedMealId = mealB,
        };
        var free = CreateEntry(soup, new DateOnly(2026, 12, 3), Rational.One, null);
        var alsoFree = CreateEntry(soup, new DateOnly(2026, 12, 4), Rational.One, null);
        foreach (var entry in new[] { answeringA, answeringB, free, alsoFree })
            await repository.AddAsync(household, entry);

        var both = await repository.ListForPlannedMealsAsync(household, [mealA, mealB, mealC]);
        var onlyC = await repository.ListForPlannedMealsAsync(household, [mealC]);

        await Assert.That(both.Select(e => e.Id)).IsEquivalentTo([answeringA.Id, answeringB.Id]);
        await Assert.That(onlyC).IsEmpty();
        await Assert.That((await repository.ListAsync(household, soup)).Count).IsEqualTo(4);
    }

    [Test]
    public async Task Replacing_changes_the_date_scale_note_and_verdicts_and_keeps_who_recorded_it_and_when()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(household);
        var (robin, ada) = (Guid.NewGuid(), Guid.NewGuid());
        var meal = Guid.NewGuid();
        var entry = CreateEntry(
            recipe,
            new DateOnly(2026, 12, 8),
            new Rational(3, 2),
            "Before",
            new EaterVerdict(robin, "Robin", Verdict.Loved, "Seconds"),
            new EaterVerdict(ada, "Ada", Verdict.Liked, null)
        ) with
        {
            PlannedMealId = meal,
        };
        await repository.AddAsync(household, entry);
        var changed = entry with
        {
            CookedOn = new DateOnly(2026, 12, 7),
            Scale = new Rational(1, 3),
            Note = null,
            Verdicts = [new EaterVerdict(robin, "Robin", Verdict.Refused, null)],
            RecordedBy = Guid.NewGuid(),
            RecordedAt = Recorded.AddYears(1),
            PlannedMealId = null,
        };

        var replaced = await repository.ReplaceAsync(household, changed);

        await Assert.That(replaced).IsTrue();
        await AssertSameAsync(
            entry with
            {
                CookedOn = changed.CookedOn,
                Scale = changed.Scale,
                Note = null,
                Verdicts = changed.Verdicts,
            },
            await repository.FindAsync(household, recipe, entry.Id)
        );
    }

    [Test]
    public async Task Replacing_again_and_again_keeps_only_the_latest_verdicts_and_none_when_there_are_none()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(household);
        var (robin, ada) = (Guid.NewGuid(), Guid.NewGuid());
        var entry = CreateEntry(
            recipe,
            new DateOnly(2026, 12, 8),
            Rational.One,
            null,
            new EaterVerdict(robin, "Robin", Verdict.Loved, null)
        );
        await repository.AddAsync(household, entry);

        await repository.ReplaceAsync(
            household,
            entry with
            {
                Verdicts = [new EaterVerdict(ada, "Ada", Verdict.Liked, null)],
            }
        );
        await repository.ReplaceAsync(
            household,
            entry with
            {
                Verdicts =
                [
                    new EaterVerdict(robin, "Robin", Verdict.Refused, null),
                    new EaterVerdict(ada, "Ada", Verdict.Refused, "No"),
                ],
            }
        );
        var twoVerdicts = await repository.FindAsync(household, recipe, entry.Id);
        await repository.ReplaceAsync(household, entry with { Verdicts = [] });

        await Assert
            .That(twoVerdicts!.Verdicts.Select(v => (v.EaterId, v.Verdict, v.Note)))
            .IsEquivalentTo([
                (robin, Verdict.Refused, (string?)null),
                (ada, Verdict.Refused, "No"),
            ]);
        await Assert
            .That((await repository.FindAsync(household, recipe, entry.Id))!.Verdicts)
            .IsEmpty();
        await Assert.That(await repository.ListRecentVerdictsAsync(household)).IsEmpty();
    }

    [Test]
    public async Task Replacing_an_entry_that_is_not_there_or_on_another_recipe_says_so_and_changes_nothing()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (stew, soup) = (await CreateRecipeAsync(household), await CreateRecipeAsync(household));
        var entry = CreateEntry(stew, new DateOnly(2026, 12, 8), Rational.One, "Kept");
        await repository.AddAsync(household, entry);

        var unknown = await repository.ReplaceAsync(household, entry with { Id = Guid.NewGuid() });
        var onAnotherRecipe = await repository.ReplaceAsync(
            household,
            entry with
            {
                RecipeId = soup,
                Note = "Moved",
            }
        );

        await Assert.That(unknown).IsFalse();
        await Assert.That(onAnotherRecipe).IsFalse();
        await Assert
            .That((await repository.FindAsync(household, stew, entry.Id))!.Note)
            .IsEqualTo("Kept");
        await Assert.That(await repository.ListAsync(household, soup)).IsEmpty();
    }

    [Test]
    public async Task Removing_an_entry_takes_its_verdicts_and_frees_its_planned_meal()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (stew, soup) = (await CreateRecipeAsync(household), await CreateRecipeAsync(household));
        var meal = Guid.NewGuid();
        var verdict = new EaterVerdict(Guid.NewGuid(), "Robin", Verdict.Loved, null);
        var entry = CreateEntry(stew, new DateOnly(2026, 12, 8), Rational.One, null, verdict) with
        {
            PlannedMealId = meal,
        };
        var kept = CreateEntry(soup, new DateOnly(2026, 12, 9), Rational.One, null, verdict);
        await repository.AddAsync(household, entry);
        await repository.AddAsync(household, kept);

        var wrongRecipe = await repository.RemoveAsync(household, soup, entry.Id);
        var removed = await repository.RemoveAsync(household, stew, entry.Id);
        var again = await repository.RemoveAsync(household, stew, entry.Id);
        var answeredAgain = CreateEntry(stew, new DateOnly(2026, 12, 10), Rational.One, null) with
        {
            PlannedMealId = meal,
        };
        await repository.AddAsync(household, answeredAgain);

        await Assert.That(wrongRecipe).IsFalse();
        await Assert.That(removed).IsTrue();
        await Assert.That(again).IsFalse();
        await Assert.That(await repository.FindAsync(household, stew, entry.Id)).IsNull();
        await Assert
            .That((await repository.ListForPlannedMealsAsync(household, [meal])).Single().Id)
            .IsEqualTo(answeredAgain.Id);
        await Assert
            .That((await repository.ListRecentVerdictsAsync(household)).Select(v => v.RecipeId))
            .IsEquivalentTo([soup]);
        await Assert.That(await repository.FindAsync(household, soup, kept.Id)).IsNotNull();
    }

    [Test]
    public async Task The_last_cooked_date_of_each_recipe_is_its_newest_and_a_recipe_with_no_entry_has_none()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (stew, soup, bread) = (
            await CreateRecipeAsync(household),
            await CreateRecipeAsync(household),
            await CreateRecipeAsync(household)
        );
        var oldest = CreateEntry(stew, new DateOnly(2026, 11, 1), Rational.One, null);
        var newest = CreateEntry(stew, new DateOnly(2026, 12, 3), Rational.One, null);
        var middle = CreateEntry(stew, new DateOnly(2026, 11, 20), Rational.One, null);
        var other = CreateEntry(soup, new DateOnly(2026, 12, 5), Rational.One, null);
        foreach (var entry in new[] { oldest, newest, middle, other })
            await repository.AddAsync(household, entry);

        var last = await repository.ListLastCookedAsync(household);

        await Assert
            .That(last.Select(l => (l.RecipeId, l.LastCookedOn)))
            .IsEquivalentTo([(stew, new DateOnly(2026, 12, 3)), (soup, new DateOnly(2026, 12, 5))]);
        await repository.RemoveAsync(household, stew, newest.Id);
        await Assert
            .That(
                (await repository.ListLastCookedAsync(household))
                    .Single(l => l.RecipeId == stew)
                    .LastCookedOn
            )
            .IsEqualTo(new DateOnly(2026, 11, 20));
        await Assert.That(last.Any(l => l.RecipeId == bread)).IsFalse();
    }

    [Test]
    public async Task Each_eaters_two_newest_verdicts_on_each_recipe_come_newest_first()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (stew, soup) = (await CreateRecipeAsync(household), await CreateRecipeAsync(household));
        var (robin, ada) = (Guid.NewGuid(), Guid.NewGuid());
        await repository.AddAsync(
            household,
            CreateEntry(
                stew,
                new DateOnly(2026, 11, 1),
                Rational.One,
                null,
                new EaterVerdict(robin, "Robin", Verdict.Loved, null),
                new EaterVerdict(ada, "Ada", Verdict.Refused, null)
            )
        );
        await repository.AddAsync(
            household,
            CreateEntry(
                stew,
                new DateOnly(2026, 12, 3),
                Rational.One,
                null,
                new EaterVerdict(robin, "Robin", Verdict.Tolerated, null)
            )
        );
        await repository.AddAsync(
            household,
            CreateEntry(
                stew,
                new DateOnly(2026, 11, 20),
                Rational.One,
                null,
                new EaterVerdict(robin, "Robin", Verdict.Liked, null)
            )
        );
        await repository.AddAsync(
            household,
            CreateEntry(
                soup,
                new DateOnly(2026, 12, 5),
                Rational.One,
                null,
                new EaterVerdict(robin, "Robin", Verdict.Refused, null)
            )
        );
        await repository.AddAsync(
            household,
            CreateEntry(soup, new DateOnly(2026, 12, 6), Rational.One, null)
        );

        var latest = await repository.ListRecentVerdictsAsync(household);

        await Assert
            .That(latest.Select(v => (v.RecipeId, v.EaterId, v.Verdict, v.CookedOn)))
            .IsEquivalentTo([
                (stew, robin, Verdict.Tolerated, new DateOnly(2026, 12, 3)),
                (stew, robin, Verdict.Liked, new DateOnly(2026, 11, 20)),
                (stew, ada, Verdict.Refused, new DateOnly(2026, 11, 1)),
                (soup, robin, Verdict.Refused, new DateOnly(2026, 12, 5)),
            ]);
        await Assert
            .That(
                latest.Where(v => v.RecipeId == stew && v.EaterId == robin).Select(v => v.Verdict)
            )
            .IsEquivalentTo([Verdict.Tolerated, Verdict.Liked], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Entries_of_one_date_are_told_apart_by_when_they_were_recorded_and_then_by_id()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (stew, soup) = (await CreateRecipeAsync(household), await CreateRecipeAsync(household));
        var eater = Guid.NewGuid();
        var day = new DateOnly(2026, 12, 3);
        CookLogEntry CreateVerdictEntry(Guid recipe, Guid id, int minutes, Verdict verdict) =>
            CreateEntry(
                recipe,
                day,
                Rational.One,
                null,
                new EaterVerdict(eater, "Robin", verdict, null)
            ) with
            {
                Id = id,
                RecordedAt = Recorded.AddMinutes(minutes),
            };
        await repository.AddAsync(household, CreateVerdictEntry(stew, HighestId, 1, Verdict.Loved));
        await repository.AddAsync(
            household,
            CreateVerdictEntry(stew, LowestId, 2, Verdict.Refused)
        );
        await repository.AddAsync(household, CreateVerdictEntry(soup, LowerId, 5, Verdict.Liked));
        await repository.AddAsync(
            household,
            CreateVerdictEntry(soup, HigherId, 5, Verdict.Tolerated)
        );

        var latest = await repository.ListRecentVerdictsAsync(household);

        await Assert
            .That(latest.Select(v => (v.RecipeId, v.Verdict)))
            .IsEquivalentTo([
                (stew, Verdict.Refused),
                (stew, Verdict.Loved),
                (soup, Verdict.Tolerated),
                (soup, Verdict.Liked),
            ]);
        await Assert
            .That(latest.Where(v => v.RecipeId == soup).Select(v => v.Verdict))
            .IsEquivalentTo([Verdict.Tolerated, Verdict.Liked], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_cannot_change_it()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var other = await CreateHouseholdAsync();
        var soup = await CreateRecipeAsync(household);
        var meal = Guid.NewGuid();
        var entry = CreateEntry(
            soup,
            new DateOnly(2026, 12, 8),
            Rational.One,
            "Mine",
            new EaterVerdict(Guid.NewGuid(), "Robin", Verdict.Liked, null)
        ) with
        {
            PlannedMealId = meal,
        };
        await repository.AddAsync(household, entry);

        var replaced = await repository.ReplaceAsync(other, entry with { Note = "Stolen" });
        var removed = await repository.RemoveAsync(other, soup, entry.Id);

        await Assert.That(await repository.ListAsync(other, soup)).IsEmpty();
        await Assert.That(await repository.FindAsync(other, soup, entry.Id)).IsNull();
        await Assert.That(await repository.ListForPlannedMealsAsync(other, [meal])).IsEmpty();
        await Assert.That(await repository.ListLastCookedAsync(other)).IsEmpty();
        await Assert.That(await repository.ListRecentVerdictsAsync(other)).IsEmpty();
        await Assert.That(replaced).IsFalse();
        await Assert.That(removed).IsFalse();
        await AssertSameAsync(entry, await repository.FindAsync(household, soup, entry.Id));
    }

    [Test]
    public async Task Removing_a_recipe_from_the_household_removes_its_entries_and_leaves_other_recipes_alone()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (gone, kept) = (await CreateRecipeAsync(household), await CreateRecipeAsync(household));
        var meal = Guid.NewGuid();
        var verdict = new EaterVerdict(Guid.NewGuid(), "Robin", Verdict.Tolerated, null);
        var goneEntry = CreateEntry(
            gone,
            new DateOnly(2026, 12, 1),
            Rational.One,
            null,
            verdict
        ) with
        {
            PlannedMealId = meal,
        };
        var keptEntry = CreateEntry(kept, new DateOnly(2026, 12, 2), Rational.One, null, verdict);
        await repository.AddAsync(household, goneEntry);
        await repository.AddAsync(household, keptEntry);

        await RemoveRecipeAsync(household, gone);

        await Assert.That(await repository.ListAsync(household, gone)).IsEmpty();
        await Assert.That(await repository.FindAsync(household, gone, goneEntry.Id)).IsNull();
        await Assert.That(await repository.ListForPlannedMealsAsync(household, [meal])).IsEmpty();
        await Assert
            .That((await repository.ListLastCookedAsync(household)).Select(l => l.RecipeId))
            .IsEquivalentTo([kept]);
        await Assert
            .That((await repository.ListRecentVerdictsAsync(household)).Select(v => v.RecipeId))
            .IsEquivalentTo([kept]);
        await Assert
            .That((await repository.ListAsync(household, kept)).Select(e => e.Id))
            .IsEquivalentTo([keptEntry.Id]);
    }

    private async Task<Guid> CreateRecipeAsync(Guid household)
    {
        var recipe = Guid.NewGuid();
        await AddRecipeAsync(household, recipe);
        return recipe;
    }

    private static CookLogEntry CreateEntry(
        Guid recipe,
        DateOnly cookedOn,
        Rational scale,
        string? note,
        params EaterVerdict[] verdicts
    ) => new(Guid.NewGuid(), recipe, cookedOn, scale, note, Recorder, Recorded, verdicts);

    private static async Task AssertSameAsync(CookLogEntry expected, CookLogEntry? actual)
    {
        await Assert.That(actual).IsNotNull();
        await Assert.That(actual!.Id).IsEqualTo(expected.Id);
        await Assert.That(actual.RecipeId).IsEqualTo(expected.RecipeId);
        await Assert.That(actual.CookedOn).IsEqualTo(expected.CookedOn);
        await Assert.That(actual.Scale).IsEqualTo(expected.Scale);
        await Assert.That(actual.Note).IsEqualTo(expected.Note);
        await Assert.That(actual.RecordedBy).IsEqualTo(expected.RecordedBy);
        await Assert.That(actual.RecordedAt).IsEqualTo(expected.RecordedAt);
        await Assert.That(actual.PlannedMealId).IsEqualTo(expected.PlannedMealId);
        await Assert
            .That(actual.Verdicts.Select(v => (v.EaterId, v.EaterName, v.Verdict, v.Note)))
            .IsEquivalentTo(
                expected.Verdicts.Select(v => (v.EaterId, v.EaterName, v.Verdict, v.Note))
            );
    }
}
