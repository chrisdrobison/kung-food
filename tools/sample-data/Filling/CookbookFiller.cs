using KungFood.Contracts;
using KungFood.SampleData.Model;

namespace KungFood.SampleData.Filling;

/// <summary>Creates the missing cookbooks, sections and recipes in them.</summary>
public static class CookbookFiller
{
    public static async Task FillCookbooksAsync(Account account, Tally tally)
    {
        var existing = await ListCookbooksAsync(account);
        foreach (var wanted in account.Data.Cookbooks ?? [])
        {
            var found = existing.FirstOrDefault(c =>
                c.Name.Equals(wanted.Name, StringComparison.OrdinalIgnoreCase)
            );
            if (found is null)
            {
                found = await account.Api.PostAsync<CookbookListItem>(
                    account.BuildPath("cookbooks"),
                    new NewCookbook(wanted.Name, wanted.Description),
                    $"Cookbook {wanted.Name}"
                );
                tally.CountAdded();
            }
            else
                tally.CountKept();

            await FillCookbookAsync(account, found.Id, wanted);
        }
    }

    public static Task<List<CookbookListItem>> ListCookbooksAsync(Account account) =>
        account.Api.GetAsync<List<CookbookListItem>>(
            account.BuildPath("cookbooks"),
            "The cookbooks"
        );

    /// <summary>Puts a recipe into a cookbook; one already in it stays as it is.</summary>
    public static Task AddRecipeAsync(Account account, Guid cookbook, Guid recipe) =>
        account.Api.PutAsync(
            account.BuildPath($"cookbooks/{cookbook}/recipes/{recipe}"),
            null,
            "Putting a recipe in a cookbook"
        );

    private static async Task FillCookbookAsync(Account account, Guid id, CookbookData wanted)
    {
        var path = account.BuildPath($"cookbooks/{id}");
        var item = $"Cookbook {wanted.Name}";
        var cookbook = await account.Api.GetAsync<CookbookDetail>(path, item);
        var held = cookbook.Recipes.Select(r => r.Id).ToHashSet();
        var sections = cookbook.Sections.ToList();
        var placed = new Dictionary<Guid, List<Guid>>();

        foreach (var key in wanted.Recipes ?? [])
            if (!held.Contains(account.FindRecipeId(key)))
                await AddRecipeAsync(account, id, account.FindRecipeId(key));

        foreach (var section in wanted.Sections ?? [])
        {
            var found = sections.FirstOrDefault(s =>
                s.Name.Equals(section.Name, StringComparison.OrdinalIgnoreCase)
            );
            if (found is null)
            {
                found = await account.Api.PostAsync<CookbookSectionItem>(
                    $"{path}/sections",
                    new CookbookSectionName(section.Name),
                    item
                );
                sections.Add(found);
            }

            var missing = section
                .Recipes.Select(account.FindRecipeId)
                .Where(recipe => !held.Contains(recipe))
                .ToList();
            foreach (var recipe in missing)
                await AddRecipeAsync(account, id, recipe);
            if (missing.Count > 0)
                placed[found.Id] = missing;
        }

        if (placed.Count > 0)
            await MoveIntoSectionsAsync(account, path, item, placed);
    }

    private static async Task MoveIntoSectionsAsync(
        Account account,
        string path,
        string item,
        Dictionary<Guid, List<Guid>> placed
    )
    {
        var cookbook = await account.Api.GetAsync<CookbookDetail>(path, item);
        var moved = placed.Values.SelectMany(ids => ids).ToHashSet();
        var sectioned = cookbook.Sections.SelectMany(s => s.RecipeIds).ToHashSet();
        var order = new CookbookOrder(
            [
                .. cookbook
                    .Recipes.Select(r => r.Id)
                    .Where(r => !moved.Contains(r) && !sectioned.Contains(r)),
            ],
            [
                .. cookbook.Sections.Select(s => new CookbookOrderSection(
                    s.Id,
                    [
                        .. s.RecipeIds.Where(r => !moved.Contains(r)),
                        .. placed.GetValueOrDefault(s.Id) ?? [],
                    ]
                )),
            ]
        );
        await account.Api.PutAsync($"{path}/order", order, item);
    }
}
