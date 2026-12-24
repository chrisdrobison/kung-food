using System.Text.Json;
using KungFood.Domain.Archives;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Text;
using KungFood.Repositories;

namespace KungFood.Interactors.Archives;

/// <summary>
/// Merges the archive's cookbooks into the household by name. A cookbook already there gets only the recipes it lacks and keeps its own
/// sections.
/// </summary>
internal sealed class CookbookRestorer(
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

        var colours = (await cookbooks.ListAsync(householdId, cancellationToken))
            .Select(c => c.Colour)
            .ToList();
        foreach (var (typed, description, recipes, sectionNames, colour, coverId) in books)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = CookbookRules.CleanName(typed);
            if (CookbookRules.FindNameProblem(name) is not null)
            {
                Unreadable.Add(
                    new(
                        ArchiveRules.Cookbooks,
                        $"A cookbook's name is blank or over {CookbookRules.NameMaxLength} characters."
                    )
                );
                continue;
            }

            var key = TextKey.BuildTextKey(name);
            var existing = await cookbooks.FindIdByNameKeyAsync(
                householdId,
                key,
                cancellationToken
            );
            if (existing is null)
            {
                var kept = recipes.Take(CookbookRules.MaxRecipes).ToList();
                var sections = SelectKeptSections(sectionNames);
                var inSection = kept.Select(r => (r.Id, Key: ToSectionKey(r.Section)))
                    .ToLookup(r => r.Key is { } key && sections.ContainsKey(key) ? key : null);
                var made = new Cookbook(
                    Guid.CreateVersion7(),
                    name,
                    KeepValidDescription(description),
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
                )
                {
                    Colour = colour ?? CookbookColours.PickLeastUsed(colours),
                    CoverRecipeId = kept.Any(r => r.Id == coverId) ? coverId : null,
                };
                if (await cookbooks.AddAsync(householdId, made, cancellationToken))
                {
                    colours.Add(made.Colour);
                    Made.Add(name);
                    if (kept.Count < recipes.Count)
                        ReportFullCookbook(name);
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
                    ReportFullCookbook(name);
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

    private void ReportFullCookbook(string name) =>
        Unreadable.Add(
            new(
                ArchiveRules.Cookbooks,
                $"The cookbook {name} can hold {CookbookRules.MaxRecipes} recipes; the rest were left out."
            )
        );

    private static string? KeepValidDescription(string? typed) =>
        CookbookRules.CleanDescription(typed) is { Length: <= CookbookRules.DescriptionMaxLength } d
            ? d
            : null;

    private static string? ToSectionKey(string? sectionName) =>
        sectionName is null ? null : TextKey.BuildTextKey(CookbookRules.CleanName(sectionName));

    /// <summary>The archive's section names that may be kept, by name key, in order.</summary>
    private static Dictionary<string, (Guid Id, string Name)> SelectKeptSections(
        IEnumerable<string> names
    )
    {
        Dictionary<string, (Guid, string)> kept = [];
        foreach (var name in names.Select(CookbookRules.CleanName))
            if (
                CookbookRules.FindNameProblem(name) is null
                && kept.Count < CookbookRules.MaxSections
            )
                kept.TryAdd(TextKey.BuildTextKey(name), (Guid.CreateVersion7(), name));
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
                    recipes.Add(
                        new ArchivedCookbookRecipe(
                            id,
                            ReadString(recipe, "section"),
                            recipe.TryGetProperty("cover", out var cover)
                                && cover.ValueKind == JsonValueKind.True
                        )
                    );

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
                        .Select(n => RejectNul(n.GetString()!)),
                ];

            books.Add(
                new ArchivedCookbook(
                    RejectNul(book.GetProperty("name").GetString() ?? ""),
                    ReadString(book, "description"),
                    recipes,
                    sections,
                    book.TryGetProperty("colour", out var colour)
                    && colour.ValueKind == JsonValueKind.String
                        ? CookbookColours.FindByName(colour.GetString())
                        : null,
                    recipes.FirstOrDefault(r => r.IsCover)?.Id
                )
            );
        }
        return books;
    }

    private static string? ReadString(JsonElement of, string property) =>
        of.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? RejectNul(value.GetString()!)
            : null;

    /// <summary>Returns the text, or throws when it holds a NUL the database cannot keep.</summary>
    private static string RejectNul(string text) =>
        text.Contains('\0') ? throw new FormatException() : text;
}
