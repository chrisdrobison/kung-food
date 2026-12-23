using System.Text;
using System.Text.RegularExpressions;
using KungFood.Contracts;

namespace KungFood.SampleData.Model;

/// <summary>Turns a recipe of the data into the API's request, with its step links.</summary>
public static partial class RecipeRequestBuilder
{
    public static NewRecipe BuildRequest(RecipeData recipe)
    {
        var lineRefs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var count = 0;
        var ingredients = new List<NewIngredientGroup>();
        foreach (var group in recipe.Ingredients)
        {
            var lines = new List<NewIngredientLine>();
            foreach (var line in group.Lines)
            {
                var lineRef = $"line{++count}";
                if ((line.Ref ?? line.Food) is { } name)
                    lineRefs.TryAdd(name, lineRef);
                lines.Add(
                    new NewIngredientLine(
                        line.Text,
                        QuantityParser.ParseQuantity(line.Quantity, recipe.Title),
                        line.Unit,
                        line.Food,
                        line.Note,
                        QuantityParser.ParseQuantity(line.QuantityTo, recipe.Title),
                        lineRef
                    )
                );
            }
            ingredients.Add(new NewIngredientGroup(group.Name, lines));
        }

        var steps = recipe
            .Steps.Select(group => new NewStepGroup(
                group.Name,
                group.Steps.Select(step => BuildStep(step, lineRefs, recipe.Title)).ToList()
            ))
            .ToList();

        return new NewRecipe(
            recipe.Title,
            ingredients,
            steps,
            Yield: recipe.Yield is { } yield
                ? new YieldDetail(
                    QuantityParser.ParseQuantity(yield.Amount, recipe.Title),
                    null,
                    yield.Unit
                )
                : null,
            PrepMinutes: recipe.PrepMinutes,
            CookMinutes: recipe.CookMinutes,
            TotalMinutes: recipe.PrepMinutes is null && recipe.CookMinutes is null
                ? null
                : (recipe.PrepMinutes ?? 0) + (recipe.CookMinutes ?? 0),
            Notes: recipe.Notes,
            Tags: recipe.Tags
        );
    }

    /// <summary>Strips the link marks of a step and records where each linked word ends up.</summary>
    private static NewStep BuildStep(
        string marked,
        Dictionary<string, string> lineRefs,
        string title
    )
    {
        var text = new StringBuilder();
        var links = new List<StepLinkRequest>();
        var copied = 0;
        foreach (Match match in LinkMark().Matches(marked))
        {
            var words = match.Groups["words"].Value;
            var name = match.Groups["ref"] is { Success: true } named ? named.Value : words;
            if (!lineRefs.TryGetValue(name, out var lineRef))
                throw new SampleDataException(
                    $"{title}: a step links to \"{name}\", which no ingredient line has."
                );

            text.Append(marked, copied, match.Index - copied);
            links.Add(new StepLinkRequest(null, lineRef, text.Length, words.Length));
            text.Append(words);
            copied = match.Index + match.Length;
        }
        text.Append(marked, copied, marked.Length - copied);
        return new NewStep(text.ToString(), links);
    }

    [GeneratedRegex(@"\[(?<words>[^\]]+)\](\((?<ref>[^)]+)\))?")]
    private static partial Regex LinkMark();
}
