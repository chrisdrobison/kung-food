using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Foods;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class KeepingPreferencesInAProposal
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<WeekProposal>> Propose(
        Caller who,
        DateOnly[] days,
        WeekPreference[] preferences,
        Guid[]? without = null,
        LockedPick[]? locked = null
    ) =>
        App.Send<Result<WeekProposal>>(
            new ProposeWeek(who, Week, days, Day(0), without ?? [], null, locked, 0, preferences)
        );

    private async Task<Recipe> Tagged(
        Caller who,
        string title,
        string tag,
        params string[] lines
    ) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    title,
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                .. lines.Select(l => new IngredientLineInput(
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
                    [],
                    Facts: new RecipeFactsInput(Tags: [tag])
                )
            )
        ).Value;

    private static WeekPreference Soups(int min, int? max = null) =>
        new(PreferenceKind.Nights, MealKind.FromTag("soup"), min, max);

    [Test]
    public async Task A_week_is_proposed_with_a_tag_a_protein_group_a_food_to_use_and_a_food_to_avoid()
    {
        var sam = await App.NewHouseholdAsync();
        var soup = await Tagged(sam, "Lentil soup", "Soup", "1 cup lentils", "2 cups spinach");
        var salmon = await App.Recipe(sam, "Baked salmon", "1 lb salmon");
        var mushrooms = await App.Recipe(sam, "Mushroom stew", "2 cups mushrooms");
        foreach (var title in new[] { "Pie", "Rice", "Chili", "Bread" })
            await App.Recipe(sam, title, "1 cup flour");

        var proposal = (
            await Propose(
                sam,
                [Day(1), Day(2), Day(3)],
                [
                    Soups(1),
                    new(PreferenceKind.Day, MealKind.FromGroup(FoodCategory.Seafood), Day: Day(2)),
                    new(PreferenceKind.UseFood, FoodId: "spinach"),
                    new(PreferenceKind.AvoidFood, FoodId: "mushroom"),
                ]
            )
        ).Value;

        var offered = proposal
            .Days.SelectMany(d => d.Alternates.Append(d.Pick!))
            .Select(r => r.RecipeId);
        await Assert.That(proposal.Days.Select(d => d.Pick!.RecipeId)).Contains(soup.Id);
        await Assert.That(proposal.Days[1].Pick!.RecipeId).IsEqualTo(salmon.Id);
        await Assert.That(offered).DoesNotContain(mushrooms.Id);
        await Assert
            .That(proposal.Preferences!.Select(p => p.Met))
            .IsEquivalentTo([true, true, true, true]);
        await Assert.That(proposal.Preferences![0].Found).IsEqualTo(1);
        await Assert.That(proposal.Preferences![2].Preference.FoodName).IsEqualTo("Spinach");
        await Assert
            .That(proposal.Days.Single(d => d.Pick!.RecipeId == soup.Id).Pick!.Reasons[0])
            .IsEqualTo("You asked for soup");
    }

    [Test]
    public async Task A_tag_is_found_by_its_key_and_comes_back_in_the_households_spelling()
    {
        var sam = await App.NewHouseholdAsync();
        await Tagged(sam, "Lentil soup", "Slow Cooker", "1 cup lentils");
        await App.Recipe(sam, "Pie", "1 cup flour");

        var proposal = (
            await Propose(
                sam,
                [Day(1)],
                [new(PreferenceKind.Nights, MealKind.FromTag("slow cooker"), 1)]
            )
        ).Value;

        await Assert.That(proposal.Preferences![0].Preference.Meal!.Tag).IsEqualTo("Slow Cooker");
        await Assert.That(proposal.Preferences![0].Met).IsTrue();
    }

    [Test]
    public async Task A_preference_that_is_not_valid_is_refused_with_why()
    {
        var sam = await App.NewHouseholdAsync();
        var kept = await App.Recipe(sam, "Kept", "1 cup flour");
        await Tagged(sam, "Lentil soup", "Soup", "1 cup lentils");

        async Task<PreferenceProblem> Refused(params WeekPreference[] preferences) =>
            (
                (ProposalPreferenceInvalid)
                    (await Propose(sam, [Day(1), Day(2)], preferences)).Errors[0]
            ).Problem;

        await Assert
            .That(
                await Refused(
                    new WeekPreference(PreferenceKind.Nights, MealKind.FromTag("stew"), 1)
                )
            )
            .IsEqualTo(PreferenceProblem.UnknownTag);
        await Assert
            .That(await Refused(new WeekPreference(PreferenceKind.UseFood, FoodId: "unobtainium")))
            .IsEqualTo(PreferenceProblem.UnknownFood);
        await Assert.That(await Refused(Soups(8))).IsEqualTo(PreferenceProblem.Counts);
        await Assert.That(await Refused(Soups(2, 1))).IsEqualTo(PreferenceProblem.Counts);
        await Assert
            .That(await Refused([.. Enumerable.Repeat(Soups(1), 13)]))
            .IsEqualTo(PreferenceProblem.TooMany);
        await Assert
            .That(
                await Refused(
                    new WeekPreference(PreferenceKind.Day, MealKind.Meatless, Day: Day(5))
                )
            )
            .IsEqualTo(PreferenceProblem.DayNotProposed);

        var onKeptDay = await Propose(
            sam,
            [Day(1), Day(2)],
            [new(PreferenceKind.Day, MealKind.Meatless, Day: Day(1))],
            locked: [new LockedPick(Day(1), kept.Id)]
        );
        await Assert
            .That(((ProposalPreferenceInvalid)onKeptDay.Errors[0]).Problem)
            .IsEqualTo(PreferenceProblem.DayKept);
    }

    [Test]
    public async Task Preferences_hold_when_others_are_asked_for_with_recipes_left_out_and_picks_kept()
    {
        var sam = await App.NewHouseholdAsync();
        var first = await Tagged(sam, "Lentil soup", "Soup", "1 cup lentils");
        var second = await Tagged(sam, "Tomato soup", "Soup", "2 tomatoes");
        var plain = await App.Recipe(sam, "Pie", "1 cup flour");
        foreach (var title in new[] { "Rice", "Chili", "Bread", "Stew" })
            await App.Recipe(sam, title, "1 cup flour");

        var one = (
            await Propose(
                sam,
                [Day(1), Day(2)],
                [Soups(1)],
                locked: [new LockedPick(Day(1), plain.Id)]
            )
        ).Value;
        var soup = one.Days[1].Pick!.RecipeId;
        var other = (
            await Propose(
                sam,
                [Day(1), Day(2)],
                [Soups(1)],
                [soup],
                [new LockedPick(Day(1), plain.Id)]
            )
        ).Value;
        var none = (await Propose(sam, [Day(1), Day(2)], [Soups(1)], [first.Id, second.Id])).Value;

        await Assert.That(new[] { first.Id, second.Id }).Contains(soup);
        await Assert.That(other.Days[1].Pick!.RecipeId).IsNotEqualTo(soup);
        await Assert.That(new[] { first.Id, second.Id }).Contains(other.Days[1].Pick!.RecipeId);
        await Assert.That(other.Preferences![0].Met).IsTrue();
        await Assert.That(none.Days.All(d => d.Pick is not null)).IsTrue();
        await Assert.That(none.Preferences![0].Met).IsFalse();
        await Assert.That(none.Preferences![0].Found).IsEqualTo(0);
    }
}
