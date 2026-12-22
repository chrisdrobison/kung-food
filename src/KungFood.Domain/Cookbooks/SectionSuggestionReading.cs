using KungFood.Domain.Text;

namespace KungFood.Domain.Cookbooks;

/// <summary>
/// The guards on what a model suggested for the recipes in no section. Pure: nothing it names is trusted past the recipes that were
/// listed and the rules a section's name and a cookbook's sections follow. A recipe no kept section holds stays in no section.
/// </summary>
public static class SectionSuggestionReading
{
    public const int MinUnsectionedToAsk = 2;
    public const int MinInNewSection = 2;
    public const int MaxNewSections = 12;
    public const int MaxTags = 5;
    public const int MaxTitleLength = 120;

    /// <param name="listed">The recipes the model was given, in the cookbook's order; number 1 is the first.</param>
    public static IReadOnlyList<SuggestedSection> Read(
        Cookbook cookbook,
        IReadOnlyList<Guid> listed,
        SectionSuggestionAnswer answer
    )
    {
        var held = cookbook.Sections.ToDictionary(s => s.NameKey);
        var groups = new List<(string Key, string Name, Guid? Id, SortedSet<int> Numbers)>();
        var placed = new HashSet<int>();

        foreach (var section in answer.Sections)
        {
            var name = CookbookRules.CleanName(section.Name);
            if (CookbookRules.FindNameProblem(name) is not null)
                continue;

            var key = TextKey.BuildTextKey(name);
            var at = groups.FindIndex(g => g.Key == key);
            if (at < 0)
            {
                held.TryGetValue(key, out var own);
                groups.Add((key, own?.Name ?? name, own?.Id, []));
                at = groups.Count - 1;
            }
            foreach (var number in section.Recipes)
                if (number >= 1 && number <= listed.Count && placed.Add(number))
                    groups[at].Numbers.Add(number);
        }

        var room = Math.Min(MaxNewSections, CookbookRules.MaxSections - cookbook.Sections.Count);
        var kept = groups
            .Where(g => g.Id is not null ? g.Numbers.Count > 0 : g.Numbers.Count >= MinInNewSection)
            .ToList();
        var made = kept.Where(g => g.Id is null).Take(Math.Max(room, 0)).ToList();

        var existing = cookbook.Sections.SelectMany(s => kept.Where(g => g.Id == s.Id));
        return
        [
            .. existing
                .Concat(made)
                .Select(g => new SuggestedSection(
                    g.Id,
                    g.Name,
                    [.. g.Numbers.Select(n => listed[n - 1])]
                )),
        ];
    }
}
