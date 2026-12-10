namespace KungFood.Domain.Foods;

/// <summary>
/// The foods the catalogue knows and the matcher that tells which of them a line's food text is about. Pure: no IO, no model.
/// </summary>
/// <remarks>
/// The rules, in order. The text is cut at its first comma and loses anything in parentheses, then each word is folded
/// (<see cref="FoodKey"/>) and a trailing phrase such as "to taste" is dropped. The whole text must then be a name of a food
/// (the food's name or one of its other names, plurals folded). If it is not, the leading descriptor words
/// (<see cref="FoodDescriptors"/>) are taken off and the rest must be a name. Nothing else matches: a text that is only part of a
/// name, or has an unknown word in it, matches no food, so "coconut milk" is never "milk" and "peanut butter" never "butter".
/// A name that two foods share is refused when the catalogue is built.
/// </remarks>
public sealed class FoodCatalogue
{
    /// <summary>Bump when a rule above or a word list changes, so what was matched before is matched again.</summary>
    public const int MatcherVersion = 1;

    private readonly Dictionary<string, Food> _byId;
    private readonly Dictionary<string, Food> _byName = [];

    public FoodCatalogue(IEnumerable<Food> foods)
    {
        Foods = [.. foods];
        _byId = new Dictionary<string, Food>(Foods.Count);
        foreach (var food in Foods)
        {
            if (!_byId.TryAdd(food.Id, food))
                throw new InvalidOperationException($"Two foods have the id '{food.Id}'.");
            foreach (var name in food.AllNames)
            {
                var key = FoodKey.Of(name);
                if (key.Length == 0)
                    throw new InvalidOperationException(
                        $"The name '{name}' of '{food.Id}' has no words."
                    );
                if (_byName.TryGetValue(key, out var owner) && owner.Id != food.Id)
                    throw new InvalidOperationException(
                        $"The name '{name}' of '{food.Id}' is also a name of '{owner.Id}'."
                    );
                _byName[key] = food;
            }
        }
    }

    public static FoodCatalogue Empty { get; } = new([]);

    public IReadOnlyList<Food> Foods { get; }

    public Food? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>The food a line's food text is about, or null when the catalogue does not know it or is in doubt.</summary>
    public Food? Match(string? foodText)
    {
        if (string.IsNullOrWhiteSpace(foodText))
            return null;

        var head = FoodKey.WithoutParentheses(foodText);
        var cut = head.IndexOfAny([',', ';']);
        var words = FoodDescriptors.WithoutTrailingPhrases(
            FoodKey.Words(cut < 0 ? head : head[..cut])
        );
        if (words.Count == 0)
            return null;
        if (_byName.TryGetValue(string.Join(' ', words), out var whole))
            return whole;

        var skipped = 0;
        while (skipped < words.Count && FoodDescriptors.IsLeading(words[skipped]))
            skipped++;
        return skipped == 0 || skipped == words.Count
            ? null
            : _byName.GetValueOrDefault(string.Join(' ', words.Skip(skipped)));
    }
}
