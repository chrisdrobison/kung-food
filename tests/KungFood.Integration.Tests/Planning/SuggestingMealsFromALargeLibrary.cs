using System.Diagnostics;
using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class SuggestingMealsFromALargeLibrary
{
    private const int Recipes = 3000;
    private const int Peanutty = 7;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    private static readonly string[] Proteins =
    [
        "1 lb chicken breast",
        "1 lb salmon",
        "1 lb ground beef",
        "1 can chickpeas",
        "4 eggs",
        "1 lb cod",
        "1 lb chicken thigh",
        "2 cups black beans",
    ];

    private static readonly string[] Fresh =
    [
        "1 onion",
        "1 leek",
        "2 cloves garlic",
        "1/2 cup parsley",
        "1/2 cup cilantro",
        "1/4 cup basil",
        "1 lemon",
        "1 cup milk",
    ];

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static string[] CreateIngredientLines(int i) =>
        [
            Proteins[i % Proteins.Length],
            Fresh[i % Fresh.Length],
            Fresh[(i / 3 + 1) % Fresh.Length],
            Fresh[(i / 5 + 2) % Fresh.Length],
            Fresh[(i / 7 + 3) % Fresh.Length],
            "1 cup rice",
            "2 tbsp olive oil",
            "1 tsp salt",
            i % Peanutty == 0 ? "1/2 cup peanuts" : "1 pinch of mystery spice no. " + i,
            "1 tub of invented relish no. " + i,
        ];

    [Test]
    public async Task A_library_of_thousands_of_recipes_still_proposes_a_week_in_good_time_and_keeps_the_food_an_eater_does_not_eat_out()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.Send<Result<Eater>>(
            new SetEaterFoods(
                sam,
                sam.AccountId,
                [new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)]
            )
        );
        foreach (var batch in Enumerable.Range(0, Recipes).Chunk(8))
            await Task.WhenAll(
                batch.Select(i =>
                    App.CreateRecipeAsync(sam, $"Recipe {i:0000}", CreateIngredientLines(i))
                )
            );
        var days = Enumerable.Range(0, 7).Select(GetDay).ToList();

        var timer = Stopwatch.StartNew();
        var proposal = (
            await App.Send<Result<WeekProposal>>(new ProposeWeek(sam, Week, days, GetDay(0), []))
        ).Value;
        timer.Stop();

        var catalogue = await App.UsePortAsync<IFoodCatalogue, FoodCatalogue>(c => c.GetAsync());
        var (read, matched) = await App.UsePortAsync<IRecipeRepository, (TimeSpan, TimeSpan)>(
            async recipes =>
            {
                var reading = Stopwatch.StartNew();
                var lines = await recipes.ListIngredientLinesAsync(sam.HouseholdId);
                reading.Stop();
                var matching = Stopwatch.StartNew();
                _ = lines
                    .GroupBy(l => l.RecipeId)
                    .ToDictionary(
                        g => g.Key,
                        g =>
                            RecipeFoods.MatchLines(
                                g.Select(l => (l.LineId, l.Text, l.Food)),
                                catalogue
                            )
                    );
                matching.Stop();
                return (reading.Elapsed, matching.Elapsed);
            }
        );
        Console.WriteLine(
            $"LARGE-LIBRARY proposal {timer.ElapsedMilliseconds} ms; lines read {read.TotalMilliseconds:0} ms; catalogue match {matched.TotalMilliseconds:0} ms"
        );

        await Assert.That(proposal.Days.Count).IsEqualTo(7);
        await Assert.That(proposal.Days.All(d => d.Pick is not null)).IsTrue();
        await Assert
            .That(
                proposal
                    .Days.SelectMany(d => d.Alternates.Prepend(d.Pick!))
                    .Any(r => int.Parse(r.Title[^4..]) % Peanutty == 0)
            )
            .IsFalse();
        await Assert.That(proposal.LeftOut).IsEqualTo(Recipes / Peanutty + 1);
        await Assert.That(timer.Elapsed).IsLessThan(Limit);
    }
}
