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

    private static ModelUsage CreateUsage() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    private static ModelUsage CreateOverCapUsage() =>
        new("a-model", 2, 0, new ModelPrice(1_000_000m, 0m));

    private static WishItem CreateWishItem(
        string kind,
        string source,
        string? tag = null,
        int? min = null,
        string? day = null,
        string? food = null
    ) => new(kind, source, tag, null, null, min, null, day, food, null);

    private static WeekWishesAnswer CreateWishesAnswer(
        IReadOnlyList<WishItem> items,
        params string[] notUnderstood
    ) => new(items, notUnderstood);

    private Task<Result<WeekWishes>> Read(Caller who, string text, params DateOnly[] days) =>
        App.Send<Result<WeekWishes>>(new ReadWeekWishes(who, Week, days, text));

    private async Task CreateTaggedRecipeAsync(Caller who, string tag) =>
        await App.Send<Result<Recipe>>(
            new CreateRecipe(
                who,
                $"A {tag} dish",
                [
                    new IngredientGroupInput(
                        null,
                        [new IngredientLineInput("1 cup lentils", null, null, null, null, null)]
                    ),
                ],
                [],
                Facts: new RecipeFactsInput(Tags: [tag])
            )
        );

    private async Task<ModelUsageSummary> GetModelUsageAsync(Caller who) =>
        await App.Send<ModelUsageSummary>(new GetModelUsage(who));

    [Test]
    public async Task Wishes_become_preferences_in_the_households_words_and_the_model_is_given_the_text_the_tags_and_the_day_names()
    {
        var sam = await App.CreateHouseholdAsync();
        await CreateTaggedRecipeAsync(sam, "Soup");
        var phrase = $"a soup night {ImportScenes.CreateUniqueWord()}";
        App.Models.Answer(
            ModelAsk.Mentioning(phrase),
            CreateWishesAnswer(
                [
                    CreateWishItem("nights", phrase, tag: "soup", min: 1),
                    CreateWishItem("use-food", "spinach", food: "spinach"),
                    CreateWishItem("night-minutes", "Tuesday quick", day: "Tuesday") with
                    {
                        Minutes = 30,
                    },
                ],
                "cheap"
            ),
            CreateUsage()
        );

        var read = (
            await Read(sam, $"{phrase}, spinach, Tuesday quick, cheap", GetDay(0), GetDay(1))
        ).Value;

        await Assert
            .That(read.Preferences)
            .IsEquivalentTo([
                new WeekPreference(PreferenceKind.Nights, MealKind.FromTag("Soup"), 1),
                new WeekPreference(PreferenceKind.UseFood, FoodId: "spinach", FoodName: "Spinach"),
            ]);
        await Assert.That(read.NightLimits).IsEquivalentTo([new WishNightLimit(GetDay(1), 30)]);
        await Assert.That(read.NotUnderstood).IsEquivalentTo(["cheap"]);
        var asked = App.Models.GetAsks(ModelAsk.Mentioning(phrase)).Single();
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
        var sam = await App.CreateHouseholdAsync();
        var phrase = $"spinach {ImportScenes.CreateUniqueWord()}";
        App.Models.Answer(
            ModelAsk.Mentioning(phrase),
            CreateWishesAnswer([CreateWishItem("use-food", phrase, food: "spinach")]),
            CreateUsage()
        );

        await Read(sam, phrase, GetDay(0));

        var usage = await GetModelUsageAsync(sam);
        await Assert.That(usage.Calls).IsEqualTo(1);
        await Assert.That(usage.SpentUsd).IsEqualTo(CreateUsage().CostUsd);
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_tag_the_household_has_no_recipe_with_is_left_out_and_its_words_come_back()
    {
        var sam = await App.CreateHouseholdAsync();
        var phrase = $"a pizza night {ImportScenes.CreateUniqueWord()}";
        App.Models.Answer(
            ModelAsk.Mentioning(phrase),
            CreateWishesAnswer([CreateWishItem("nights", phrase, tag: "Pizza", min: 1)]),
            CreateUsage()
        );

        var read = (await Read(sam, phrase, GetDay(0))).Value;

        await Assert.That(read.Preferences).IsEmpty();
        await Assert.That(read.NotUnderstood).IsEquivalentTo([phrase]);
    }

    [Test]
    public async Task An_answer_that_is_not_in_the_schema_is_refused_and_still_recorded_as_used()
    {
        var sam = await App.CreateHouseholdAsync();
        var phrase = $"soup {ImportScenes.CreateUniqueWord()}";
        App.Models.AnswerNonConforming(ModelAsk.Mentioning(phrase), "not json", CreateUsage());

        var read = await Read(sam, phrase, GetDay(0));

        await Assert.That(read.IsFailed).IsTrue();
        await Assert.That(read.Errors[0]).IsTypeOf<ModelAnswerNotUsable>();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task With_no_model_the_wishes_are_refused_as_unavailable()
    {
        var sam = await App.CreateHouseholdAsync();

        var read = await Read(sam, $"soup {ImportScenes.CreateUniqueWord()}", GetDay(0));

        await Assert.That(read.Errors[0]).IsTypeOf<ModelUnavailable>();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_at_its_cap_is_refused_and_the_model_is_never_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        var spending = $"spend {ImportScenes.CreateUniqueWord()}";
        var later = $"later {ImportScenes.CreateUniqueWord()}";
        App.Models.Answer(
            ModelAsk.Mentioning(spending),
            CreateWishesAnswer([]),
            CreateOverCapUsage()
        );
        App.Models.Answer(ModelAsk.Mentioning(later), CreateWishesAnswer([]), CreateUsage());
        await Read(sam, spending, GetDay(0));

        var read = await Read(sam, later, GetDay(0));

        await Assert.That(read.Errors[0]).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(later))).IsEmpty();
    }

    [Test]
    public async Task Text_that_is_blank_or_over_500_characters_and_days_that_are_not_valid_are_refused_before_the_model_is_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        var long500 = $"{ImportScenes.CreateUniqueWord()} {new string('a', 500)}";

        var blank = await Read(sam, "  ", GetDay(0));
        var tooLong = await Read(sam, long500, GetDay(0));
        var noDays = await Read(sam, "soup");
        var otherWeek = await Read(sam, "soup", GetDay(8));

        await Assert.That(blank.Errors[0]).IsTypeOf<WishTextInvalid>();
        await Assert.That(tooLong.Errors[0]).IsTypeOf<WishTextInvalid>();
        await Assert.That(noDays.Errors[0]).IsTypeOf<ProposalDaysInvalid>();
        await Assert.That(otherWeek.Errors[0]).IsTypeOf<ProposalDaysInvalid>();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(long500))).IsEmpty();
    }
}
