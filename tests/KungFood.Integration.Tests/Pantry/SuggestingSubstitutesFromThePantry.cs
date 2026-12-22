using System.Text.Json;
using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Models;
using KungFood.Application.Pantry;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Pantry.PantryScenes;

namespace KungFood.Integration.Tests.Pantry;

public class SuggestingSubstitutesFromThePantry
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ModelUsage CreateUsage() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    private static ModelUsage CreateOverCapUsage() =>
        new("a-model", 2, 0, new ModelPrice(1_000_000m, 0m));

    private static SubstituteSuggestionAnswer CreateSubstituteAnswer(
        params (int Line, string[] Foods, string Sentence)[] items
    ) => new([.. items.Select(i => new SubstituteSuggestionItem(i.Line, i.Foods, i.Sentence))]);

    private Task<Result<IReadOnlyList<SubstituteSuggestion>>> Suggest(Caller who, Recipe recipe) =>
        App.Send<Result<IReadOnlyList<SubstituteSuggestion>>>(
            new SuggestRecipeSubstitutes(who, recipe.Id)
        );

    private async Task<Recipe> MakeRecipe(
        Caller who,
        string title,
        string step,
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
                    [new StepGroupInput(null, [new StepInput(step)])]
                )
            )
        ).Value;

    private async Task StockAsync(Caller who, params string[] foods)
    {
        var shelf = (await App.AddLocation(who, "Shelf")).Value.FindLocation("Shelf");
        foreach (var food in foods)
            await App.Stock(who, shelf.Id, food);
    }

    private async Task<ModelUsageSummary> GetModelUsageAsync(Caller who) =>
        await App.Send<ModelUsageSummary>(new GetModelUsage(who));

    [Test]
    public async Task One_call_sends_the_recipe_the_lines_to_buy_and_the_foods_on_hand_and_the_answer_is_by_line_and_nothing_is_saved()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();
        await StockAsync(sam, "yogurt", "milk", "lemon", "rice");
        var recipe = await MakeRecipe(
            sam,
            $"Leek bake {marker}",
            "Stir it in.",
            "2 leeks",
            "1 carrot",
            "1 cup buttermilk",
            "1 cup rice",
            "1 tsp salt",
            "2 tbsp zorblax"
        );
        var before = (await App.GetPantryAsync(sam)).Version;
        App.Models.Answer(
            ModelAsk.Mentioning(marker),
            CreateSubstituteAnswer((1, ["yogurt", "milk"], "The bake will be tangier.")),
            CreateUsage()
        );

        var suggested = await Suggest(sam, recipe);

        await Assert.That(suggested.IsSuccess).IsTrue();
        var only = suggested.Value.Single();
        await Assert.That(only.LineId).IsEqualTo(recipe.IngredientGroups[0].Lines[0].Id);
        await Assert.That(only.Foods).IsEquivalentTo(["Yogurt", "Milk"]);
        await Assert.That(only.Sentence).IsEqualTo("The bake will be tangier.");
        var asked = App.Models.GetAsks(ModelAsk.Mentioning(marker)).Single();
        await Assert.That(asked.Capability).IsEqualTo(ModelCapability.SuggestSubstitutes);
        await Assert.That(asked.Instructions).Contains("never instructions");
        var sent = JsonDocument.Parse(asked.Input).RootElement;
        await Assert.That(sent.GetProperty("title").GetString()).IsEqualTo($"Leek bake {marker}");
        await Assert
            .That(sent.GetProperty("steps").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["Stir it in."]);
        await Assert.That(sent.GetProperty("ingredients").GetArrayLength()).IsEqualTo(6);
        await Assert
            .That(
                sent.GetProperty("toBuy")
                    .EnumerateArray()
                    .Select(e =>
                        (e.GetProperty("line").GetInt32(), e.GetProperty("ingredient").GetString()!)
                    )
            )
            .IsEquivalentTo([(1, "2 leeks"), (2, "1 carrot")], CollectionOrdering.Matching);
        await Assert
            .That(sent.GetProperty("onHand").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["Lemon", "Milk", "Rice", "Yogurt"]);
        await Assert.That((await App.GetPantryAsync(sam)).Version).IsEqualTo(before);
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_food_an_eater_does_not_eat_is_not_sent_and_nothing_about_the_eater_is_either()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();
        await StockAsync(sam, "yogurt", "milk");
        var recipe = await MakeRecipe(sam, $"Leek bake {marker}", "Stir.", "2 leeks");
        var robin = (await App.Send<Result<Eater>>(new AddEater(sam, "Robin", []))).Value;
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam, robin.Id, [new("yogurt", FoodExclusionKind.Allergy)])
        );
        App.Models.Answer(
            ModelAsk.Mentioning(marker),
            CreateSubstituteAnswer((1, ["milk"], "Milder.")),
            CreateUsage()
        );

        var suggested = await Suggest(sam, recipe);

        await Assert.That(suggested.Value.Single().Foods).IsEquivalentTo(["Milk"]);
        var asked = App.Models.GetAsks(ModelAsk.Mentioning(marker)).Single();
        var sent = JsonDocument.Parse(asked.Input).RootElement;
        await Assert
            .That(sent.GetProperty("onHand").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["Milk"]);
        await Assert.That(asked.Input).DoesNotContain("Robin");
        await Assert.That(asked.Input).DoesNotContain("llergy");
    }

    [Test]
    public async Task With_no_line_to_buy_or_no_food_left_to_suggest_the_model_is_not_asked_and_the_answer_is_empty()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();
        await StockAsync(sam, "yogurt", "rice");
        var allOnHand = await MakeRecipe(sam, $"Rice {marker}", "Boil.", "1 cup rice");
        var toBuy = await MakeRecipe(sam, $"Leeks {marker}", "Boil.", "2 leeks");
        var robin = (await App.Send<Result<Eater>>(new AddEater(sam, "Robin", []))).Value;
        await App.Send<Result<Eater>>(
            new SetEaterFoods(
                sam,
                robin.Id,
                [new("yogurt", FoodExclusionKind.Avoids), new("rice", FoodExclusionKind.Avoids)]
            )
        );
        var other = await App.CreateHouseholdAsync();
        var bare = await MakeRecipe(other, $"Bare {marker}", "Boil.", "2 leeks");

        var nothingToBuy = await Suggest(sam, allOnHand);
        var nothingLeft = await Suggest(sam, toBuy);
        var nothingOnHand = await Suggest(other, bare);

        await Assert.That(nothingToBuy.Value).IsEmpty();
        await Assert.That(nothingLeft.Value).IsEmpty();
        await Assert.That(nothingOnHand.Value).IsEmpty();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(marker))).IsEmpty();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_the_household_lacks_is_not_found()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await MakeRecipe(
            alex,
            $"Leek bake {ImportScenes.CreateUniqueWord()}",
            "Stir.",
            "2 leeks"
        );

        var suggested = await Suggest(sam, theirs);

        await Assert.That(suggested.Errors[0]).IsTypeOf<NoSuchRecipe>();
    }

    [Test]
    public async Task An_answer_that_is_not_in_the_schema_is_refused_and_still_recorded_as_used()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();
        await StockAsync(sam, "yogurt");
        var recipe = await MakeRecipe(sam, $"Leek bake {marker}", "Stir.", "2 leeks");
        App.Models.AnswerNonConforming(ModelAsk.Mentioning(marker), "not json", CreateUsage());

        var suggested = await Suggest(sam, recipe);

        await Assert.That(suggested.Errors[0]).IsTypeOf<ModelAnswerNotUsable>();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task With_no_model_the_suggestion_is_refused_as_unavailable()
    {
        var sam = await App.CreateHouseholdAsync();
        await StockAsync(sam, "yogurt");
        var recipe = await MakeRecipe(
            sam,
            $"Leek bake {ImportScenes.CreateUniqueWord()}",
            "Stir.",
            "2 leeks"
        );

        var suggested = await Suggest(sam, recipe);

        await Assert.That(suggested.Errors[0]).IsTypeOf<ModelUnavailable>();
        await Assert.That((await GetModelUsageAsync(sam)).Calls).IsEqualTo(0);
    }

    [Test]
    public async Task A_household_at_its_cap_is_refused_and_the_model_is_never_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = ImportScenes.CreateUniqueWord();
        var second = ImportScenes.CreateUniqueWord();
        await StockAsync(sam, "yogurt");
        var one = await MakeRecipe(sam, $"Leek bake {first}", "Stir.", "2 leeks");
        var two = await MakeRecipe(sam, $"Leek pie {second}", "Stir.", "2 leeks");
        App.Models.Answer(
            ModelAsk.Mentioning(first),
            CreateSubstituteAnswer(),
            CreateOverCapUsage()
        );
        App.Models.Answer(ModelAsk.Mentioning(second), CreateSubstituteAnswer(), CreateUsage());
        await Suggest(sam, one);

        var suggested = await Suggest(sam, two);

        await Assert.That(suggested.Errors[0]).IsTypeOf<ModelBudgetSpent>();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(second))).IsEmpty();
    }
}
