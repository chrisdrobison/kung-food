using System.Text.Json;
using KungFood.Domain.Archives;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Text;
using KungFood.Repositories;

namespace KungFood.Interactors.Archives;

/// <summary>
/// Puts the archive's cookbooks in the household: one that is missing is made by name with its recipes in the archive's order; one with the same
/// name key gets only the recipes it lacks, at the end of those in no section, and keeps its own sections. A recipe the archive names that is not
/// in the household is left out. A section the archive names that breaks a rule is left out and its recipes are put in no section.
/// </summary>
internal sealed class ArchiveCookbooks(
    Guid householdId,
    ICookbookRepository cookbooks,
    DateTimeOffset now
)
{
    public List<string> Made { get; } = [];

    public List<string> Filled { get; } = [];

    public List<ArchiveUnreadable> Unreadable { get; } = [];

    public async Task ApplyAsync(
        byte[] json,
        IReadOnlyDictionary<string, Guid> recipeByPath,
        CancellationToken cancellationToken
    )
    {
        List<ArchivedCookbook> books;
        try
        {
            books = Read(json, recipeByPath);
        }
        catch (Exception bad)
            when (bad
                    is JsonException
                        or InvalidOperationException
                        or FormatException
                        or KeyNotFoundException
            )
        {
            Unreadable.Add(
                new(ArchiveRules.Cookbooks, "This is not a cookbooks file that Kung Food made.")
            );
            return;
        }

        foreach (var (typed, description, recipes, sectionNames) in books)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = CookbookRules.CleanName(typed);
            if (CookbookRules.NameProblem(name) is not null)
            {
                Unreadable.Add(
                    new(
                        ArchiveRules.Cookbooks,
                        $"A cookbook's name is blank or over {CookbookRules.NameMaxLength} characters."
                    )
                );
                continue;
            }

            var key = TextKey.Of(name);
            var existing = await cookbooks.FindIdByNameKeyAsync(
                householdId,
                key,
                cancellationToken
            );
            if (existing is null)
            {
                var kept = recipes.Take(CookbookRules.MaxRecipes).ToList();
                var sections = Sections(sectionNames);
                var inSection = kept.Select(r => (r.Id, Key: KeyOf(r.Section)))
                    .ToLookup(r => r.Key is { } key && sections.ContainsKey(key) ? key : null);
                var made = new Cookbook(
                    Guid.CreateVersion7(),
                    name,
                    Description(description),
                    now,
                    now,
                    [.. inSection[null].Select(r => r.Id)],
                    [
                        .. sections.Select(x => new CookbookSection(
                            x.Value.Id,
                            x.Value.Name,
                            [.. inSection[x.Key].Select(r => r.Id)]
                        )),
                    ]
                );
                if (await cookbooks.AddAsync(householdId, made, cancellationToken))
                {
                    Made.Add(name);
                    if (kept.Count < recipes.Count)
                        Full(name);
                    if (sections.Count < sectionNames.Count)
                        Unreadable.Add(
                            new(
                                ArchiveRules.Cookbooks,
                                $"Sections of the cookbook {name} were left out: a name is blank, over {CookbookRules.NameMaxLength} characters or used twice, or there are over {CookbookRules.MaxSections}."
                            )
                        );
                    continue;
                }
                existing = await cookbooks.FindIdByNameKeyAsync(
                    householdId,
                    key,
                    cancellationToken
                );
            }

            if (
                existing is not { } id
                || await cookbooks.FindAsync(householdId, id, cancellationToken) is not { } book
            )
                continue;

            var held = book.RecipeIds.ToHashSet();
            var added = 0;
            foreach (var recipe in recipes.Select(r => r.Id).Where(r => !held.Contains(r)))
            {
                if (held.Count >= CookbookRules.MaxRecipes)
                {
                    Full(name);
                    break;
                }
                await cookbooks.AddRecipeAsync(
                    householdId,
                    id,
                    recipe,
                    now,
                    null,
                    cancellationToken
                );
                held.Add(recipe);
                added++;
            }
            if (added > 0)
                Filled.Add(book.Name);
        }
    }

    private void Full(string name) =>
        Unreadable.Add(
            new(
                ArchiveRules.Cookbooks,
                $"The cookbook {name} can hold {CookbookRules.MaxRecipes} recipes; the rest were left out."
            )
        );

    private static string? Description(string? typed) =>
        CookbookRules.CleanDescription(typed) is { Length: <= CookbookRules.DescriptionMaxLength } d
            ? d
            : null;

    private static string? KeyOf(string? sectionName) =>
        sectionName is null ? null : TextKey.Of(CookbookRules.CleanName(sectionName));

    // The sections the archive names that may be kept, by name key, in the archive's order.
    private static Dictionary<string, (Guid Id, string Name)> Sections(IEnumerable<string> names)
    {
        Dictionary<string, (Guid, string)> kept = [];
        foreach (var name in names.Select(CookbookRules.CleanName))
            if (CookbookRules.NameProblem(name) is null && kept.Count < CookbookRules.MaxSections)
                kept.TryAdd(TextKey.Of(name), (Guid.CreateVersion7(), name));
        return kept;
    }

    private static List<ArchivedCookbook> Read(
        byte[] json,
        IReadOnlyDictionary<string, Guid> recipeByPath
    )
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        List<ArchivedCookbook> books = [];
        foreach (var book in document.RootElement.GetProperty("cookbooks").EnumerateArray())
        {
            List<ArchivedCookbookRecipe> recipes = [];
            foreach (var recipe in book.GetProperty("recipes").EnumerateArray())
                if (
                    recipe.GetProperty("path").GetString() is { } path
                    && recipeByPath.TryGetValue(path, out var id)
                    && !recipes.Any(r => r.Id == id)
                )
                    recipes.Add(new ArchivedCookbookRecipe(id, Text(recipe, "section")));

            List<string> sections = [];
            if (
                book.TryGetProperty("sections", out var named)
                && named.ValueKind == JsonValueKind.Array
            )
                sections =
                [
                    .. named
                        .EnumerateArray()
                        .Where(n => n.ValueKind == JsonValueKind.String)
                        .Select(n => NoNul(n.GetString()!)),
                ];

            books.Add(
                new ArchivedCookbook(
                    NoNul(book.GetProperty("name").GetString() ?? ""),
                    Text(book, "description"),
                    recipes,
                    sections
                )
            );
        }
        return books;
    }

    private static string? Text(JsonElement of, string property) =>
        of.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? NoNul(value.GetString()!)
            : null;

    // A NUL cannot be kept by the database.
    private static string NoNul(string text) =>
        text.Contains('\0') ? throw new FormatException() : text;
}
