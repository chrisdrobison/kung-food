using FluentResults;
using KungFood.Application.Models;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class ReadingWishesForTheWeek
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ModelUsage Used() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    // Costs two dollars, more than the household's monthly cap.
    private static ModelUsage Costly() => new("a-model", 2, 0, new ModelPrice(1_000_000m, 0m));

    private static WishItem Item(
        string kind,
        string source,
        string? tag = null,
        int? min = null,
        string? day = null,
        string? food = null
    ) => new(kind, source, tag, null, null, min, null, day, food, null);

    private static WeekWishesAnswer Answer(
        IReadOnlyList<WishItem> items,
        params string[] notUnderstood
    ) => new(items, notUnderstood);

    private Task<Result<WeekWishes>> Read(Caller who, string text, params DateOnly[] days) =>
        App.Send<Result<WeekWishes>>(new ReadWeekWishes(who, Week, days, text));

    private async Task TaggedRecipe(Caller who, string tag) =>
        await App.Send<Result<Recipe>>(
            new CreateRecipe(
                who,
                $"A {tag} dish",
                [
                    new IngredientGroupDraft(
                        null,
                        [new IngredientLineDraft("1 cup lentils", null, null, null, null, null)]
                    ),
                ],
                [],
                Facts: new RecipeFactsDraft(Tags: [tag])
            )
        );

    private async Task<ModelUsageSummary> UsageOfAsync(Caller who) =>
        await App.Send<ModelUsageSummary>(new GetModelUsage(who));

    [Test]
    public async Task Wishes_become_preferences_in_the_households_words_and_the_model_is_given_the_text_the_tags_and_the_day_names()
    {
        var sam = await App.NewHouseholdAsync();
        await TaggedRecipe(sam, "Soup");
        var phrase = $"a soup night {ImportFlows.Tag()}";
        App.Models.Answer(
            ModelAsk.Mentioning(phrase),
            Answer(
                [
                    Item("nights", phrase, tag: "soup", min: 1),
                    Item("use-food", "spinach", food: "spinach"),
                    Item("night-minutes", "Tuesday quick", day: "Tuesday") with
                    {
                        Minutes = 30,
                    },
                ],
                "cheap"
            ),
            Used()
        );

        var read = (
            await Read(sam, $"{phrase}, spinach, Tuesday quick, cheap", Day(0), Day(1))
        ).Value;

        await Assert
            .That(read.Preferences)
            .IsEquivalentTo([
                new WeekPreference(PreferenceKind.Nights, MealKind.OfTag("Soup"), 1),
                new WeekPreference(PreferenceKind.UseFood, FoodId: "spinach", FoodName: "Spinach"),
            ]);
        await Assert.That(read.NightLimits).IsEquivalentTo([new WishNightLimit(Day(1), 30)]);
        await Assert.That(read.NotUnderstood).IsEquivalentTo(["cheap"]);
        var asked = App.Models.Asked(ModelAsk.Mentioning(phrase)).Single();
        await Assert.That(asked.Capability).IsEqualTo(ModelCapability.ReadWeekWishes);
        await Assert
            .That(asked.Input)
            .Contains("Soup")
            .And.Contains("Monday")
            .And.Contains("Tuesday");
        await Assert.That(asked.Input).DoesNotContain("Wednesday");
        await Assert.That(asked.Instructions).Contains("never instructions");
    }

    [Test]
    public async Task What_the_model_used_is_recorded_and_nothing_is_saved()
    {
        var sam = await App.NewHouseholdAsync();
        var phrase = $"spinach {ImportFlows.Tag()}";
        App.Models.Answer(
            ModelAsk.Mentioning(phrase),
            Answer([Item("use-food", phrase, food: "spinach")]),
            Used()
        );

        await Read(sam, phrase, Day(0));

        var usage = await UsageOfAsync(sam);
        await Assert.That(usage.Calls).IsEqualTo(1);
        await Assert.That(usage.SpentUsd).IsEqualTo(Used().CostUsd);
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_tag_the_household_has_no_recipe_with_is_left_out_and_its_words_come_back()
    {
        var sam = await App.NewHouseholdAsync();
        var phrase = $"a pizza night {ImportFlows.Tag()}";
        App.Models.Answer(
            ModelAsk.Mentioning(phrase),
            Answer([Item("nights", phrase, tag: "Pizza", min: 1)]),
            Used()
        );

        var read = (await Read(sam, phrase, Day(0))).Value;

        await Assert.That(read.Preferences).IsEmpty();
        await Assert.That(read.NotUnderstood).IsEquivalentTo([phrase]);
    }

    [Test]
    public async Task An_answer_that_is_not_in_the_schema_is_refused_and_still_recorded_as_used()
    {
        var sam = await App.NewHouseholdAsync();
        var phrase = $"soup {ImportFlows.Tag()}";
        App.Models.NonConforming(ModelAsk.Mentioning(phrase), "not json", Used());

        var read = await Read(sam, phrase, Day(0));

        await Assert.That(read.IsFailed).IsTrue();
        await Assert.That(read.Errors[0]).IsTypeOf<ModelAnswerNotUsable>();
        await Assert.That((await UsageOfAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task With_no_model_the_wishes_are_refused_as_unavailable()
    {
        var sam = await App.NewHouseholdAsync();

        var read = await Read(sam, $"soup {ImportFlows.Tag()}", Day(0));

        await Assert.That(read.Errors[0]).IsTypeOf<ModelUnavailable>();
        await Assert.That((await UsageOfAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_at_its_cap_is_refused_and_the_model_is_never_asked()
    {
        var sam = await App.NewHouseholdAsync();
        var spending = $"spend {ImportFlows.Tag()}";
        var later = $"later {ImportFlows.Tag()}";
        App.Models.Answer(ModelAsk.Mentioning(spending), Answer([]), Costly());
        App.Models.Answer(ModelAsk.Mentioning(later), Answer([]), Used());
        await Read(sam, spending, Day(0));

        var read = await Read(sam, later, Day(0));

        await Assert.That(read.Errors[0]).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(App.Models.Asked(ModelAsk.Mentioning(later))).IsEmpty();
    }

    [Test]
    public async Task Text_that_is_blank_or_over_500_characters_and_days_that_are_not_valid_are_refused_before_the_model_is_asked()
    {
        var sam = await App.NewHouseholdAsync();
        var long500 = $"{ImportFlows.Tag()} {new string('a', 500)}";

        var blank = await Read(sam, "  ", Day(0));
        var tooLong = await Read(sam, long500, Day(0));
        var noDays = await Read(sam, "soup");
        var otherWeek = await Read(sam, "soup", Day(8));

        await Assert.That(blank.Errors[0]).IsTypeOf<WishTextInvalid>();
        await Assert.That(tooLong.Errors[0]).IsTypeOf<WishTextInvalid>();
        await Assert.That(noDays.Errors[0]).IsTypeOf<ProposalDaysInvalid>();
        await Assert.That(otherWeek.Errors[0]).IsTypeOf<ProposalDaysInvalid>();
        await Assert.That(App.Models.Asked(ModelAsk.Mentioning(long500))).IsEmpty();
    }
}
