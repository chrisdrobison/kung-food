using System.Text.Json;
using KungFood.Domain.Archives;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Text;
using KungFood.Repositories;

namespace KungFood.Interactors.Archives;

/// <summary>
/// Puts the archive's cookbooks in the household: one that is missing is made by name with its recipes in the archive's order; one with the same
/// name key gets only the recipes it lacks, at its end. A recipe the archive names that is not in the household is left out.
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
        List<(string Name, string? Description, List<Guid> Recipes)> books;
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

        foreach (var (typed, description, recipes) in books)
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
                var made = new Cookbook(
                    Guid.CreateVersion7(),
                    name,
                    Description(description),
                    now,
                    now,
                    kept
                );
                if (await cookbooks.AddAsync(householdId, made, cancellationToken))
                {
                    Made.Add(name);
                    if (kept.Count < recipes.Count)
                        Full(name);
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
            foreach (var recipe in recipes.Where(r => !held.Contains(r)))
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

    private static List<(string Name, string? Description, List<Guid> Recipes)> Read(
        byte[] json,
        IReadOnlyDictionary<string, Guid> recipeByPath
    )
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        List<(string, string?, List<Guid>)> books = [];
        foreach (var book in document.RootElement.GetProperty("cookbooks").EnumerateArray())
        {
            List<Guid> recipes = [];
            foreach (var recipe in book.GetProperty("recipes").EnumerateArray())
                if (
                    recipe.GetProperty("path").GetString() is { } path
                    && recipeByPath.TryGetValue(path, out var id)
                    && !recipes.Contains(id)
                )
                    recipes.Add(id);

            books.Add(
                (
                    NoNul(book.GetProperty("name").GetString() ?? ""),
                    book.TryGetProperty("description", out var description)
                    && description.ValueKind == JsonValueKind.String
                        ? NoNul(description.GetString()!)
                        : null,
                    recipes
                )
            );
        }
        return books;
    }

    // A NUL cannot be kept by the database.
    private static string NoNul(string text) =>
        text.Contains('\0') ? throw new FormatException() : text;
}
