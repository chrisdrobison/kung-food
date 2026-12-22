namespace KungFood.Domain.Foods;

/// <summary>
/// The fixed words that may stand in front of a food without changing which food it is ("large", "fresh", "chopped"), and the
/// phrases that may end a food text ("to taste"). A word that can change the food ("ground", "dried", "hot", "whole", a colour) is
/// not on the list; those foods are in the catalogue under their full names.
/// </summary>
public static class FoodDescriptors
{
    private static readonly string[] Leading =
    [
        "fresh",
        "freshly",
        "raw",
        "ripe",
        "ripened",
        "overripe",
        "firm",
        "large",
        "medium",
        "small",
        "big",
        "extra",
        "jumbo",
        "mini",
        "baby",
        "thin",
        "thick",
        "thinly",
        "thickly",
        "finely",
        "coarsely",
        "roughly",
        "lightly",
        "heaping",
        "heaped",
        "level",
        "packed",
        "loosely",
        "chopped",
        "diced",
        "minced",
        "sliced",
        "grated",
        "shredded",
        "cubed",
        "halved",
        "quartered",
        "trimmed",
        "peeled",
        "pitted",
        "seeded",
        "cored",
        "stemmed",
        "deveined",
        "rinsed",
        "drained",
        "washed",
        "cleaned",
        "crumbled",
        "torn",
        "shaved",
        "julienned",
        "mashed",
        "softened",
        "melted",
        "cooled",
        "chilled",
        "cold",
        "warm",
        "lukewarm",
        "room",
        "temperature",
        "boneless",
        "skinless",
        "organic",
        "natural",
        "good",
        "quality",
        "high",
        "best",
        "unsalted",
        "salted",
        "unsweetened",
        "toasted",
        "roasted",
        "blanched",
        "uncooked",
        "cooked",
        "frozen",
        "thawed",
        "plain",
        "pure",
        "real",
        "store",
        "bought",
        "homemade",
        "prepared",
        "low",
        "reduced",
        "fat",
        "sodium",
        "free",
        "nonfat",
        "lowfat",
        "light",
        "lite",
        "range",
        "sharp",
        "mild",
        "mature",
        "aged",
        "unbleached",
        "bleached",
        "virgin",
        "fine",
        "coarse",
        "skim",
        "of",
        "sprig",
        "bunch",
        "handful",
        "pinch",
        "dash",
        "piece",
        "slice",
        "head",
        "stalk",
        "rib",
        "clove",
    ];

    private static readonly string[] Trailing =
    [
        "to taste",
        "as needed",
        "for serving",
        "for garnish",
        "for garnishing",
        "for dusting",
        "for frying",
        "for greasing",
        "for brushing",
        "for the pan",
        "if needed",
        "optional",
        "divided",
        "plus more",
        "or more",
        "as desired",
        "to serve",
        "for topping",
        "for sprinkling",
        "for drizzling",
        "for decoration",
    ];

    private static readonly HashSet<string> LeadingKeys = [.. Leading.Select(FoodKey.BuildFoodKey)];

    private static readonly IReadOnlyList<IReadOnlyList<string>> TrailingPhrases =
    [
        .. Trailing.Select(FoodKey.SplitWords).OrderByDescending(words => words.Count),
    ];

    /// <summary>How many fixed words and phrases the lists hold.</summary>
    public static int Count => Leading.Length + Trailing.Length;

    public static bool IsLeading(string word) => LeadingKeys.Contains(word);

    /// <summary>The words with every trailing phrase taken off the end.</summary>
    public static IReadOnlyList<string> WithoutTrailingPhrases(IReadOnlyList<string> words)
    {
        var kept = words;
        var shortened = true;
        while (shortened)
        {
            shortened = false;
            foreach (var phrase in TrailingPhrases)
            {
                if (
                    kept.Count > phrase.Count
                    && kept.Skip(kept.Count - phrase.Count).SequenceEqual(phrase)
                )
                {
                    kept = [.. kept.Take(kept.Count - phrase.Count)];
                    shortened = true;
                    break;
                }
            }
        }
        return kept;
    }
}
