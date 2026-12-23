namespace KungFood.Domain.Foods;

/// <summary>The known foods, and the matcher that finds which of them a line's food text is about.</summary>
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

    public const int SearchLimit = 20;

    private readonly Dictionary<string, Food> _byId;
    private readonly Dictionary<string, Food> _byName = [];
    private readonly List<(string Key, string Name, Food Food)> _names = [];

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
                var key = FoodKey.BuildFoodKey(name);
                if (key.Length == 0)
                    throw new InvalidOperationException(
                        $"The name '{name}' of '{food.Id}' has no words."
                    );
                if (_byName.TryGetValue(key, out var owner) && owner.Id != food.Id)
                    throw new InvalidOperationException(
                        $"The name '{name}' of '{food.Id}' is also a name of '{owner.Id}'."
                    );
                _byName[key] = food;
                _names.Add((key, name, food));
            }
        }
    }

    public static FoodCatalogue Empty { get; } = new([]);

    public IReadOnlyList<Food> Foods { get; }

    public Food? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>
    /// The foods one of whose names is the text, starts with it, has a word that starts with it or contains it, in that order, a food
    /// matched by its own name before one matched as well by another, then by name. Case, accents and plurals do not matter. At most
    /// <see cref="SearchLimit"/>. When no name holds the text, the food <see cref="Match"/> finds, if any; blank text finds none.
    /// </summary>
    public IReadOnlyList<FoodMatch> Search(string? text)
    {
        var query = FoodKey.BuildFoodKey(text ?? "");
        if (query.Length == 0)
            return [];

        FoodMatch[] found =
        [
            .. _names
                .Select(n => (n.Food, n.Name, Rank: RankName(n.Key, query)))
                .Where(n => n.Rank >= 0)
                .GroupBy(n => n.Food.Id)
                // Stable, so the own name, listed first, wins a tie.
                .Select(g => g.OrderBy(n => n.Rank).First())
                .Select(n =>
                    (
                        n.Rank,
                        Match: new FoodMatch(
                            n.Food,
                            n.Name == n.Food.Name ? null : n.Name,
                            n.Rank == 0
                        )
                    )
                )
                .OrderBy(n => n.Rank)
                .ThenBy(n => n.Match.MatchedName is not null)
                .ThenBy(n => n.Match.Food.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(n => n.Match.Food.Id, StringComparer.Ordinal)
                .Select(n => n.Match)
                .Take(SearchLimit),
        ];
        if (found.Length > 0)
            return found;

        return Match(text) is { } food ? [new FoodMatch(food, null, false)] : [];
    }

    private static int RankName(string key, string query) =>
        key == query ? 0
        : key.StartsWith(query, StringComparison.Ordinal) ? 1
        : key.Contains(' ' + query, StringComparison.Ordinal) ? 2
        : key.Contains(query, StringComparison.Ordinal) ? 3
        : -1;

    /// <summary>The food one of whose names is the text, by <see cref="FoodKey"/>, with no descriptor words taken off; null when none.</summary>
    public Food? FindByName(string name) => _byName.GetValueOrDefault(FoodKey.BuildFoodKey(name));

    /// <summary>The words of a food text that <see cref="Match"/> reads, as one key; empty when there are none.</summary>
    public static string BuildHeadKey(string? foodText) =>
        string.Join(' ', SplitHeadWords(foodText));

    /// <summary>The words before the first comma, without parentheses and a trailing phrase such as "to taste".</summary>
    private static IReadOnlyList<string> SplitHeadWords(string? foodText)
    {
        if (string.IsNullOrWhiteSpace(foodText))
            return [];

        var head = FoodKey.WithoutParentheses(foodText);
        var cut = head.IndexOfAny([',', ';']);
        return FoodDescriptors.WithoutTrailingPhrases(
            FoodKey.SplitWords(cut < 0 ? head : head[..cut])
        );
    }

    /// <summary>The food a line's food text is about, or null when the catalogue does not know it or is in doubt.</summary>
    public Food? Match(string? foodText)
    {
        var words = SplitHeadWords(foodText);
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
