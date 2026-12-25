using KungFood.SampleData.Model;

namespace KungFood.SampleData.Generating;

/// <summary>Makes recipes from the dish parts. A number always gives the same recipe, and no two numbers the same title.</summary>
public static class RecipeGenerator
{
    // Every fourth recipe is sweet.
    private const int SweetEvery = 4;

    public static (RecipeData Recipe, string Section) GenerateRecipe(
        LargeHouseholdData data,
        int number,
        int photoPercent
    )
    {
        var sweet = number % SweetEvery == 0;
        var family = data.Families[sweet ? 1 : 0];
        var (main, side, flavor, form) = PickParts(
            family,
            sweet ? number / SweetEvery : number - number / SweetEvery
        );

        string FillSlots(string pattern) =>
            pattern
                .Replace("{main}", main.Words)
                .Replace("{side}", side.Words)
                .Replace("{flavor}", flavor.Words);
        string FillStep(string pattern) =>
            pattern
                .Replace("{main}", main.Lines[0].Food)
                .Replace("{side}", side.Lines[0].Food)
                .Replace("{flavor}", flavor.Lines[0].Food);

        var recipe = new RecipeData(
            NameKey(number),
            data.Account.Key,
            FillSlots(form.Title),
            form.Yield,
            form.PrepMinutes,
            form.CookMinutes,
            [.. form.Tags.Concat(main.Tags).Concat(side.Tags).Concat(flavor.Tags).Distinct()],
            null,
            HasPhoto(number, photoPercent) ? form.Photos[number % form.Photos.Count] : null,
            [
                new IngredientGroupData(
                    null,
                    [
                        .. NameFirstLine(main, "main"),
                        .. NameFirstLine(side, "side"),
                        .. NameFirstLine(flavor, "flavor"),
                        .. form.Lines,
                    ]
                ),
            ],
            [new StepGroupData(null, [.. form.Steps.Select(FillStep)])]
        );
        return (recipe, form.Section);
    }

    public static string NameKey(int number) => $"recipe-{number}";

    /// <summary>Walks every combination once, in steps that change all the parts from one recipe to the next.</summary>
    private static (DishPartData, DishPartData, DishPartData, DishFormData) PickParts(
        DishFamilyData family,
        int position
    )
    {
        var (mains, sides, flavors, forms) = family;
        var total = mains.Count * sides.Count * flavors.Count * forms.Count;
        if (position > total)
            throw new SampleDataException($"The dish parts make only {total} different dishes.");

        var stride = (int)(total * 0.618);
        while (FindCommonDivisor(stride, total) != 1)
            stride++;
        var pick = (int)((long)position * stride % total);

        var form = forms[pick % forms.Count];
        pick /= forms.Count;
        var main = mains[pick % mains.Count];
        pick /= mains.Count;
        var side = sides[pick % sides.Count];
        return (main, side, flavors[pick / sides.Count], form);
    }

    private static int FindCommonDivisor(int a, int b) => b == 0 ? a : FindCommonDivisor(b, a % b);

    /// <summary>Spreads the photos evenly; a higher percentage keeps every photo of a lower one.</summary>
    private static bool HasPhoto(int number, int percent) => number * 37 % 100 < percent;

    private static IEnumerable<IngredientLineData> NameFirstLine(DishPartData part, string name) =>
        part.Lines.Select((line, index) => index == 0 ? line with { Ref = name } : line);
}
