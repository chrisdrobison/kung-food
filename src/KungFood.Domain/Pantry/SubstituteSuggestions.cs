using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Pantry;

/// <summary>
/// The guards on what a model suggested for the lines of a recipe that are to buy. Pure: the answer is never trusted past the
/// catalogue's own matcher, the model names no id and no amount, and a suggestion that is not usable whole is left out.
/// </summary>
public static class SubstituteSuggestions
{
    public const int MaxFoods = 3;
    public const int MaxSentenceLength = 90;

    /// <summary>The lines whose fit is to buy, and no other, numbered from 1 in recipe order.</summary>
    public static IReadOnlyList<SubstituteLine> ToBuy(
        IEnumerable<RecipeLineText> lines,
        RecipePantryFit fit,
        FoodCatalogue catalogue
    )
    {
        var toBuy = fit.Lines.Where(l => l.Fit == LineFit.ToBuy).Select(l => l.LineId).ToHashSet();
        List<SubstituteLine> asked = [];
        foreach (var line in lines.Where(l => toBuy.Contains(l.LineId)))
            if (catalogue.Match(line.Text, line.Food) is { } food)
                asked.Add(new SubstituteLine(asked.Count + 1, line.LineId, food.Id));
        return asked;
    }

    /// <summary>
    /// What may be shown, by line in the order asked. Only the first suggestion a line gets is looked at: its foods must each match
    /// one catalogue food that is in <paramref name="onHand"/>, be 1 to 3 and not include the food the line is for. Its sentence is kept only
    /// when it is trimmed 1 to 90 characters, ends in a full stop and holds no digit; the foods are kept without it.
    /// </summary>
    public static IReadOnlyList<SubstituteSuggestion> Read(
        SubstituteSuggestionAnswer answer,
        IReadOnlyList<SubstituteLine> asked,
        IReadOnlySet<string> onHand,
        FoodCatalogue catalogue
    )
    {
        var byNumber = asked.ToDictionary(l => l.Number);
        HashSet<int> seen = [];
        List<(int Number, SubstituteSuggestion Suggestion)> kept = [];

        foreach (var item in answer.Suggestions)
        {
            if (!byNumber.TryGetValue(item.Line, out var line) || !seen.Add(item.Line))
                continue;
            if (FoodsOf(item.Foods, line, onHand, catalogue) is not { } foods)
                continue;
            kept.Add((line.Number, new(line.LineId, foods, SentenceOf(item.Sentence))));
        }

        return [.. kept.OrderBy(k => k.Number).Select(k => k.Suggestion)];
    }

    private static IReadOnlyList<string>? FoodsOf(
        IReadOnlyList<string> names,
        SubstituteLine line,
        IReadOnlySet<string> onHand,
        FoodCatalogue catalogue
    )
    {
        if (names.Count is 0 or > MaxFoods)
            return null;

        List<Food> foods = [];
        foreach (var name in names)
        {
            if (
                catalogue.Match(name) is not { } food
                || !onHand.Contains(food.Id)
                || food.Id == line.FoodId
            )
                return null;
            if (foods.All(f => f.Id != food.Id))
                foods.Add(food);
        }
        return [.. foods.Select(f => f.Name)];
    }

    private static string? SentenceOf(string? sentence)
    {
        var trimmed = sentence?.Trim();
        return
            string.IsNullOrEmpty(trimmed)
            || trimmed.Length > MaxSentenceLength
            || !trimmed.EndsWith('.')
            || trimmed.Any(char.IsDigit)
            ? null
            : trimmed;
    }
}
