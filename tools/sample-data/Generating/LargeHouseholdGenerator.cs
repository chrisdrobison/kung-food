using KungFood.Contracts;
using KungFood.SampleData.Model;

namespace KungFood.SampleData.Generating;

/// <summary>Makes a sample set of one household of the requested size. A larger request contains every smaller one.</summary>
public static class LargeHouseholdGenerator
{
    // The API refuses a cookbook with more.
    private const int CookbookMaxRecipes = 500;

    public static SampleSet GenerateSet(
        LargeHouseholdData data,
        GenerationRequest request,
        string photoFolder
    )
    {
        var generated = Enumerable
            .Range(1, request.Recipes)
            .Select(number => RecipeGenerator.GenerateRecipe(data, number, request.PhotoPercent))
            .ToList();
        var household = data.Account with
        {
            Cookbooks =
            [
                .. Enumerable
                    .Range(0, request.Cookbooks)
                    .Select(index => GenerateCookbook(data, index, generated)),
            ],
            CookLog =
            [
                .. Enumerable
                    .Range(1, request.Recipes)
                    .Where(number => number % 3 == 0)
                    .SelectMany(number => GenerateCookLog(data, number)),
            ],
        };
        return new SampleSet(
            [.. generated.Select(g => g.Recipe)],
            new HouseholdsData([household], null),
            photoFolder
        );
    }

    /// <summary>Makes one cookbook. The first holds a quarter of the recipes, the others fewer and fewer; every other one has sections.</summary>
    private static CookbookData GenerateCookbook(
        LargeHouseholdData data,
        int index,
        List<(RecipeData Recipe, string Section)> generated
    )
    {
        var occasions = data.CookbookOccasions;
        var themes = data.CookbookThemes;
        var occasion = index % occasions.Count;
        var name =
            $"{occasions[occasion]} {themes[(index / occasions.Count + occasion) % themes.Count]}";
        var every = index == 0 ? 4 : 9 + index;
        var held = generated
            .Where((_, position) => position % every == index % every)
            .Take(CookbookMaxRecipes)
            .ToList();
        return index % 2 == 0
            ? new CookbookData(
                name,
                null,
                [
                    .. held.GroupBy(g => g.Section)
                        .Select(s => new CookbookSectionData(
                            s.Key,
                            [.. s.Select(g => g.Recipe.Key)]
                        )),
                ],
                null
            )
            : new CookbookData(name, null, null, [.. held.Select(g => g.Recipe.Key)]);
    }

    /// <summary>Makes one to three past cookings of a recipe, spread over a year.</summary>
    private static IEnumerable<CookLogData> GenerateCookLog(LargeHouseholdData data, int number)
    {
        var verdicts = Enum.GetValues<CookLogVerdictKind>();
        for (var time = 0; time <= number / 3 % 3; time++)
        {
            var seed = number + time;
            yield return new CookLogData(
                RecipeGenerator.NameKey(number),
                3 + (number * 37 + time * 101) % 360,
                seed % 2 == 0 ? data.CookNotes[seed % data.CookNotes.Count] : null,
                (data.Account.Eaters ?? []).ToDictionary(
                    eater => eater.Name,
                    eater => verdicts[(seed + eater.Name.Length) % verdicts.Length]
                )
            );
        }
    }
}
